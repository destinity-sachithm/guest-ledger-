using Dapper;
using GuestLedger.Domain.Entities;
using GuestLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public interface IGlDeepAnalysisRepository
{
    Task<GlDeepAnalysisResponse> GetDeepAnalysisAsync(int propertyId, DateOnly businessDate, CancellationToken ct = default);
}

public class GlDeepAnalysisRepository : IGlDeepAnalysisRepository
{
    private readonly HotelDbContext _db;
    private readonly ILogger<GlDeepAnalysisRepository> _logger;

    public GlDeepAnalysisRepository(HotelDbContext db, ILogger<GlDeepAnalysisRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<GlDeepAnalysisResponse> GetDeepAnalysisAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default)
    {
        _logger.LogInformation("GL deep analysis for PropertyId={PropertyId}, Date={Date}", propertyId, businessDate);

        var date = businessDate.ToDateTime(TimeOnly.MinValue);
        var dateEnd = date.AddDays(1);
        var conn = _db.Database.GetDbConnection();

        // 1. BreakUp by Room Category + Charge Code (revenue only, tax shown separately)
        var breakUpCategories = (await SqlMapper.QueryAsync<BreakUpCategoryRow>(conn,
            @"SELECT
                ISNULL(RC.Name, 'Unknown') AS RoomCategory,
                ISNULL(CC.Name, 'Unknown') AS ChargeCode,
                ISNULL(SUM(B.Amount), 0) AS Revenue,
                0 AS Tax
              FROM FolioWisePostingBreakUp B WITH(NOLOCK)
              LEFT JOIN RoomCategories RC WITH(NOLOCK) ON B.RoomCategoryId = RC.Id
              LEFT JOIN ChargeCodes CC WITH(NOLOCK) ON B.ChargeCodeId = CC.Id
              WHERE B.[Date] = @BusinessDate AND B.PropertyId = @PropertyId
              GROUP BY RC.Name, CC.Name
              HAVING ABS(SUM(ISNULL(B.Amount, 0))) > 0.01
              ORDER BY RC.Name, CC.Name",
            new { BusinessDate = date, PropertyId = propertyId },
            commandTimeout: 30)).ToList();

        // 2. BreakUp Tax by Tax Type
        var breakUpTaxes = (await SqlMapper.QueryAsync<BreakUpTaxRow>(conn,
            @"SELECT ISNULL(C.Name, 'Unknown') AS TaxType, SUM(ISNULL(B.Amount, 0)) AS Amount
              FROM FolioWisePostingBreakUpWiseTax B WITH(NOLOCK)
              LEFT JOIN TaxTypes C WITH(NOLOCK) ON B.TaxTypeId = C.Id
              WHERE B.ChargeDate = @BusinessDate AND B.PropertyId = @PropertyId
              GROUP BY C.Name
              HAVING ABS(SUM(ISNULL(B.Amount, 0))) > 0.01
              ORDER BY C.Name",
            new { BusinessDate = date, PropertyId = propertyId },
            commandTimeout: 30)).ToList();

        // 3. Per Charge Code tax breakdown
        var categoryTaxRaw = (await SqlMapper.QueryAsync<(string ChargeCode, decimal ChargeTotal, string TaxType, decimal TaxAmount)>(conn,
            @"SELECT D.Name AS ChargeCode, ISNULL(B.ChargeTotal, 0) AS ChargeTotal,
                     ISNULL(T.Name, 'Unknown') AS TaxType, ISNULL(TX.TaxAmount, 0) AS TaxAmount
              FROM (SELECT ChargeCodeId, SUM(ISNULL(Amount, 0)) AS ChargeTotal
                    FROM FolioWisePostingBreakUp WITH(NOLOCK)
                    WHERE [Date] = @BusinessDate AND PropertyId = @PropertyId GROUP BY ChargeCodeId) B
              INNER JOIN ChargeCodes D WITH(NOLOCK) ON B.ChargeCodeId = D.Id
              LEFT JOIN (SELECT ChargeCodeId, TaxTypeId, SUM(ISNULL(Amount, 0)) AS TaxAmount
                         FROM FolioWisePostingBreakUpWiseTax WITH(NOLOCK)
                         WHERE ChargeDate = @BusinessDate AND PropertyId = @PropertyId
                         GROUP BY ChargeCodeId, TaxTypeId) TX ON B.ChargeCodeId = TX.ChargeCodeId
              LEFT JOIN TaxTypes T WITH(NOLOCK) ON TX.TaxTypeId = T.Id
              ORDER BY D.Name, T.Name",
            new { BusinessDate = date, PropertyId = propertyId },
            commandTimeout: 30)).ToList();

        var categoryTaxComparisons = categoryTaxRaw
            .GroupBy(r => r.ChargeCode)
            .Select(g => new CategoryTaxComparison
            {
                ChargeCode = g.Key,
                ChargeTotal = g.First().ChargeTotal,
                TaxTotal = g.Sum(r => r.TaxAmount),
                TaxBreakdown = g.Where(r => r.TaxAmount != 0).Select(r => new TaxBreakdownItem
                {
                    TaxType = r.TaxType,
                    Amount = r.TaxAmount,
                    Percentage = g.First().ChargeTotal != 0 ? Math.Round(r.TaxAmount / g.First().ChargeTotal * 100, 2) : 0
                }).ToList()
            }).OrderBy(c => c.ChargeCode).ToList();

        // 4. BreakUp vs Folio comparison per Room Category
        //    BreakUp side: already have from query 1
        //    Folio side: get from FolioDetails + FolioDetailsHistory grouped by RoomCategory
        var folioByRoomCat = (await SqlMapper.QueryAsync<(string RoomCategory, decimal Revenue, decimal Tax)>(conn,
            @"SELECT
                ISNULL(RC.Name, 'Unknown') AS RoomCategory,
                SUM(ISNULL(FD.ChargeAmount, 0)) AS Revenue,
                ISNULL(SUM(TX.TaxTotal), 0) AS Tax
              FROM (
                  SELECT FolioDetailID, FolioHeaderID, ChargeAmount, RoomID, ChargeDate, RefDocNo, ChargeCodeID
                  FROM FolioDetails WITH(NOLOCK) WHERE CONVERT(DATE, ChargeDate) = @BusinessDate AND IsDirectRoomPosting = 1
                  UNION ALL
                  SELECT FolioDetailID, FolioHeaderID, ChargeAmount, RoomID, ChargeDate, RefDocNo, ChargeCodeID
                  FROM FolioDetailsHistory WITH(NOLOCK) WHERE CONVERT(DATE, ChargeDate) = @BusinessDate AND IsDirectRoomPosting = 1
              ) FD
              INNER JOIN FolioHeader FH WITH(NOLOCK) ON FD.FolioHeaderID = FH.FolioHeaderID AND FH.PropertyID = @PropertyId
              LEFT JOIN RoomDetails RD WITH(NOLOCK) ON FD.RoomID = RD.Id
              LEFT JOIN RoomCategories RC WITH(NOLOCK) ON RD.RoomCategoryId = RC.Id
              LEFT JOIN (
                  SELECT FolioDetailID, SUM(ISNULL(Amount, 0)) AS TaxTotal FROM (
                      SELECT FolioDetailID, Amount FROM FoliowiseTaxDetails WITH(NOLOCK)
                      UNION ALL
                      SELECT FolioDetailID, Amount FROM FoliowiseTaxDetailsHistory WITH(NOLOCK)
                  ) TT GROUP BY FolioDetailID
              ) TX ON FD.FolioDetailID = TX.FolioDetailID
              WHERE FD.ChargeCodeID IN (SELECT DISTINCT ChargeCodeId FROM FolioWisePostingBreakUp WITH(NOLOCK) WHERE PropertyId = @PropertyId AND [Date] = @BusinessDate)
              GROUP BY RC.Name
              ORDER BY RC.Name",
            new { BusinessDate = date, PropertyId = propertyId },
            commandTimeout: 60)).ToList();

        var folioDict = folioByRoomCat.ToDictionary(f => f.RoomCategory, f => (f.Revenue, f.Tax));

        // Merge BreakUp vs Folio per Room Category
        var breakUpByRoomCat = breakUpCategories
            .GroupBy(b => b.RoomCategory)
            .ToDictionary(g => g.Key, g => (Revenue: g.Sum(b => b.Revenue), Tax: g.Sum(b => b.Tax)));

        var allRoomCats = breakUpByRoomCat.Keys.Union(folioDict.Keys).OrderBy(k => k).ToList();

        var roomCategoryComparisons = allRoomCats.Select(rc =>
        {
            breakUpByRoomCat.TryGetValue(rc, out var bp);
            folioDict.TryGetValue(rc, out var fo);
            return new RoomCategoryComparison
            {
                RoomCategory = rc,
                BreakUp_Revenue = bp.Revenue,
                BreakUp_Tax = bp.Tax,
                Folio_Revenue = fo.Revenue,
                Folio_Tax = fo.Tax,
            };
        }).ToList();

        // 5. GL entries — find TxnNos via Room Sale (INH) account, then load ALL entries
        var masterIdParam = propertyId.ToString("D5");

        // Step A: Find Room Sale TxnNos (INH = In-House guest ledger debit account)
        var roomSaleTxnNos = (await SqlMapper.QueryAsync<string>(conn,
            @"SELECT DISTINCT TxnNo FROM (
                SELECT TxnNo FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate AND modname='H'
                  AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                UNION ALL
                SELECT TxnNo FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate AND modname='H'
                  AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
              ) T",
            new { MasterID = masterIdParam, TxnDate = date }, commandTimeout: 30)).ToList();

        // Step B: Load ALL entries for those TxnNos (full narration breakdown)
        var glDetailRows = new List<GlDetailRow>();
        if (roomSaleTxnNos.Count > 0)
        {
            glDetailRows = (await SqlMapper.QueryAsync<GlDetailRow>(conn,
                @"SELECT TxnNo, Narration, AccCode,
                         CASE WHEN drcr='C' THEN accamount ELSE accamount*-1 END AS Amount,
                         drcr AS DrCr, SysDate
                  FROM (
                      SELECT TxnNo, Narration, AccCode, drcr, accamount, SysDate
                      FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                      WHERE MASTERID=@MasterID AND txndate=@TxnDate AND modname='H' AND TxnNo IN @TxnNos
                      UNION ALL
                      SELECT TxnNo, Narration, AccCode, drcr, accamount, SysDate
                      FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                      WHERE MASTERID=@MasterID AND txndate=@TxnDate AND modname='H' AND TxnNo IN @TxnNos
                  ) X
                  ORDER BY TxnNo, Narration",
                new { MasterID = masterIdParam, TxnDate = date, TxnNos = roomSaleTxnNos },
                commandTimeout: 60)).ToList();
        }

        // 7. GL narration-level comparison: parse "ChargeType : RoomCategory" pattern
        //    GL narrations: "Room Charge : Deluxe Room King", "Food Allocation-Room : Premium Room King",
        //    "Beverage Allocation-Room : Superior Sea Side King"
        //    Credits = positive (revenue), Debits = negative (adjustments)
        var knownRoomCategories = breakUpCategories.Select(b => b.RoomCategory).Distinct().ToHashSet();
        var breakUpDict = breakUpCategories
            .ToDictionary(b => (b.RoomCategory, b.ChargeCode), b => b.Revenue);

        // Parse narrations with " : " where right side is a known room category
        var glParsed = glDetailRows
            .Where(r => r.Narration.Contains(" : "))
            .Select(r =>
            {
                var colonIdx = r.Narration.IndexOf(" : ");
                var chargeTypePart = r.Narration[..colonIdx].Trim();
                var roomCategoryPart = r.Narration[(colonIdx + 3)..].Trim();
                return new { r.TxnNo, GlChargeType = chargeTypePart, RoomCategory = roomCategoryPart, r.Amount, r.Narration, IsKnownRoom = knownRoomCategories.Contains(roomCategoryPart) };
            })
            .ToList();

        // Map GL charge type names to ACTUAL BreakUp charge code names from the data
        // GL "Room Charge" → BreakUp "Accommodation" (whatever spelling the DB has)
        // GL "Food Allocation-Room" → BreakUp "Food"
        // GL "Beverage Allocation-Room" → BreakUp "Beverage"
        var actualChargeCodeNames = breakUpCategories.Select(b => b.ChargeCode).Distinct().ToList();
        _logger.LogInformation("BreakUp charge codes: {Codes}", string.Join(", ", actualChargeCodeNames));

        string MapGlChargeToBreakUp(string glChargeType)
        {
            if (glChargeType.StartsWith("Room Charge", StringComparison.OrdinalIgnoreCase))
                return actualChargeCodeNames.FirstOrDefault(n => n.StartsWith("Accom", StringComparison.OrdinalIgnoreCase)) ?? "Accommodation";
            if (glChargeType.Contains("Food", StringComparison.OrdinalIgnoreCase))
                return actualChargeCodeNames.FirstOrDefault(n => n.Contains("Food", StringComparison.OrdinalIgnoreCase)) ?? "Food";
            if (glChargeType.Contains("Beverage", StringComparison.OrdinalIgnoreCase))
                return actualChargeCodeNames.FirstOrDefault(n => n.Contains("Beverage", StringComparison.OrdinalIgnoreCase)) ?? "Beverage";
            return actualChargeCodeNames.FirstOrDefault(n => n.Equals(glChargeType, StringComparison.OrdinalIgnoreCase)) ?? glChargeType;
        }

        // Build comparison: sum ALL TxnNos per RoomCategory × ChargeCode, compare with BreakUp
        // Night audit GL is generated FROM BreakUp, so they match. Extra manual TxnNos create the difference.
        var narrationComparisons = glParsed
            .Where(r => r.IsKnownRoom)
            .GroupBy(r => (r.RoomCategory, ChargeCode: MapGlChargeToBreakUp(r.GlChargeType)))
            .Select(g =>
            {
                breakUpDict.TryGetValue((g.Key.RoomCategory, g.Key.ChargeCode), out var buAmount);
                return new GlNarrationComparison
                {
                    RoomCategory = g.Key.RoomCategory,
                    ChargeCode = g.Key.ChargeCode,
                    GlChargeType = g.First().GlChargeType,
                    TxnNo = string.Join(", ", g.Select(r => r.TxnNo).Distinct()),
                    GlAmount = g.Sum(r => r.Amount),
                    BreakUpAmount = buAmount,
                    Narration = g.First().Narration,
                };
            })
            .OrderBy(r => r.RoomCategory).ThenBy(r => r.ChargeCode)
            .ToList();

        // Capture unmatched GL revenue entries (REIN AccCode prefix = Revenue In-house)
        // e.g. "Rebate Posting : Accomodation Charge" from manual entries — not in BreakUp
        var matchedNarrationSet = new HashSet<string>(glParsed.Where(r => r.IsKnownRoom).Select(r => r.Narration));
        var unmatchedRevenue = glDetailRows
            .Where(r => r.AccCode.StartsWith("REIN", StringComparison.OrdinalIgnoreCase)
                        && !matchedNarrationSet.Contains(r.Narration)
                        && r.Narration != "Room Sale")
            .GroupBy(r => r.Narration.Trim())
            .Select(g => new GlNarrationComparison
            {
                RoomCategory = "— Manual GL Entry —",
                ChargeCode = g.Key,
                GlChargeType = "Manual/Rebate",
                TxnNo = string.Join(", ", g.Select(r => r.TxnNo).Distinct()),
                GlAmount = g.Sum(r => r.Amount),
                BreakUpAmount = 0,
                Narration = g.Key,
            })
            .ToList();
        narrationComparisons.AddRange(unmatchedRevenue);

        _logger.LogInformation("Narration comparisons: {Count}, mismatches: {Mismatches}, unmatched revenue: {Unmatched}",
            narrationComparisons.Count, narrationComparisons.Count(n => n.HasMismatch), unmatchedRevenue.Count);

        // GL tax amounts — group by AccCode (LICL prefix = liability/tax accounts)
        // Same AccCode used across night audit and manual entries:
        //   LICL00010019 = Service Charge, LICL00010072 = SSCL, LICL00010038 = VAT
        // Use the shortest narration per AccCode as label (night audit has clean names)
        var glTaxes = glDetailRows
            .Where(r => r.AccCode.StartsWith("LICL", StringComparison.OrdinalIgnoreCase))
            .GroupBy(r => r.AccCode)
            .Select(g =>
            {
                // Night audit narration is the cleanest label (e.g. "Service Charge 10%", "SSCL", "VAT")
                var cleanLabel = g.OrderBy(r => r.Narration.Length).First().Narration.Trim();
                // Map to actual BreakUp tax type name for exact matching
                var buTaxName = breakUpTaxes.FirstOrDefault(t =>
                    t.TaxType.StartsWith(cleanLabel.Split(' ')[0], StringComparison.OrdinalIgnoreCase))?.TaxType ?? cleanLabel;
                return new BreakUpTaxRow
                {
                    TaxType = buTaxName,
                    Amount = g.Sum(r => r.Amount),
                };
            })
            .OrderBy(t => t.TaxType)
            .ToList();

        // Collect unmatched entries (taxes, Room Sale, rebates, non-room-category narrations)
        var matchedNarrations = new HashSet<string>(glParsed.Where(r => r.IsKnownRoom).Select(r => r.Narration));
        var glUnmatchedEntries = glDetailRows
            .Where(r => !matchedNarrations.Contains(r.Narration))
            .GroupBy(r => (r.TxnNo, r.Narration, r.AccCode, r.DrCr))
            .Select(g => new GlUnmatchedEntry
            {
                TxnNo = g.Key.TxnNo,
                Narration = g.Key.Narration,
                AccCode = g.Key.AccCode,
                DrCr = g.Key.DrCr,
                Amount = g.Sum(r => r.Amount),
            })
            .OrderBy(r => r.TxnNo).ThenBy(r => r.Narration)
            .ToList();

        // Per-transaction Room Sale summary (debit side = total charged to guest ledger)
        var glTransactionSummary = glDetailRows
            .Where(r => r.Narration == "Room Sale")
            .GroupBy(r => r.TxnNo)
            .Select(g => new CategoryComparisonRow
            {
                Category = $"TxnNo: {g.Key}",
                GlNarration = $"Room Sale (posted {g.First().SysDate:yyyy-MM-dd HH:mm})",
                GlAmount = Math.Abs(g.Sum(r => r.Amount)),
                BreakUpRevenue = 0,
                BreakUpTax = 0,
            }).ToList();

        if (glTransactionSummary.Count > 0)
        {
            glTransactionSummary[0].BreakUpRevenue = breakUpCategories.Sum(b => b.Revenue);
            glTransactionSummary[0].BreakUpTax = breakUpTaxes.Sum(t => t.Amount);
        }

        var categoryComparisons = glTransactionSummary;

        // 8. Transaction investigation — diagnose each TxnNo
        var breakUpRevTotal = breakUpCategories.Sum(b => b.Revenue);
        var breakUpTaxTotal = breakUpTaxes.Sum(t => t.Amount);
        var breakUpGrandTotal = breakUpRevTotal + breakUpTaxTotal;

        var transactionDiagnoses = glDetailRows
            .GroupBy(r => r.TxnNo)
            .Select(txnGroup =>
            {
                var txnNo = txnGroup.Key;
                var entries = txnGroup.ToList();
                var firstEntry = entries.First();
                var postedDate = firstEntry.SysDate;
                var daysAfter = (int)(postedDate.Date - date.Date).TotalDays;

                // Classify transaction type by TxnNo prefix
                var prefix = txnNo.Length >= 2 ? txnNo[..2] : txnNo;
                var txnType = prefix switch
                {
                    "JO" => "Night Audit (Journal)",
                    "BO" => "Manual/Batch Entry",
                    _ when txnNo.StartsWith("J") => "Journal Entry",
                    _ when txnNo.StartsWith("B") => "Batch Entry",
                    _ => "Unknown"
                };

                // Room Sale = DR entry (guest ledger debit) — stored as negative since we did CR=positive
                var roomSaleAmount = Math.Abs(entries.Where(e => e.Narration == "Room Sale").Sum(e => e.Amount));

                // Revenue entries = CR entries with " : " pattern matching room categories
                var revenueEntries = entries.Where(e => e.Narration.Contains(" : ") && e.DrCr == "C").ToList();
                var revenueTotal = revenueEntries.Sum(e => e.Amount);

                // Tax entries = entries with known tax narrations
                var taxNarrations = new[] { "Service Charge", "SSCL", "VAT", "SC For", "SSCL For", "VAT For" };
                var taxEntries = entries.Where(e => taxNarrations.Any(t => e.Narration.StartsWith(t, StringComparison.OrdinalIgnoreCase))).ToList();
                var taxTotal = taxEntries.Sum(e => e.Amount);

                // Summarise key narrations
                var narrationSummary = entries
                    .Where(e => e.Narration != "Room Sale")
                    .GroupBy(e => e.Narration)
                    .Select(g => $"{g.Key}: {g.Sum(e => e.Amount):N2} ({g.First().DrCr})")
                    .ToList();

                // Build diagnosis
                var diag = new GlTransactionDiagnosis
                {
                    TxnNo = txnNo,
                    TxnType = txnType,
                    TxnPrefix = prefix,
                    BusinessDate = date,
                    PostedDate = postedDate,
                    DaysAfterBusinessDate = daysAfter,
                    RoomSaleAmount = roomSaleAmount,
                    RevenueTotal = revenueTotal,
                    TaxTotal = taxTotal,
                    EntryCount = entries.Count,
                    NarrationSummary = narrationSummary,
                };

                // Diagnosis logic
                if (txnType.Contains("Night Audit"))
                {
                    if (daysAfter <= 1)
                    {
                        diag.Severity = "info";
                        diag.Diagnosis = $"Standard night audit posting. {entries.Count} GL entries posted on {postedDate:yyyy-MM-dd HH:mm}, " +
                            $"1 day after business date. Room Sale DR={roomSaleAmount:N2}, Revenue CR={revenueTotal:N2}, Tax CR={taxTotal:N2}.";
                        diag.Impact = "This is the correct night audit transaction. Revenue and tax entries are expected.";
                        diag.CorrectionAction = "No action needed — this is the expected night audit GL posting.";
                    }
                    else
                    {
                        diag.Severity = "warning";
                        diag.Diagnosis = $"Night audit posting but posted {daysAfter} days after business date ({postedDate:yyyy-MM-dd HH:mm}). " +
                            $"This may indicate a re-run or late night audit.";
                        diag.Impact = $"Room Sale amount {roomSaleAmount:N2} may duplicate existing entries if night audit was already run.";
                        diag.CorrectionAction = "Verify if this is a re-run. If duplicate, reverse this transaction in eFinancials.";
                    }
                }
                else if (txnType.Contains("Manual") || txnType.Contains("Batch"))
                {
                    // Check if it's a rebate/correction
                    var hasRebate = entries.Any(e => e.Narration.Contains("Rebate", StringComparison.OrdinalIgnoreCase));
                    var hasTaxCorrection = entries.Any(e =>
                        e.Narration.Contains("SC For Outlet", StringComparison.OrdinalIgnoreCase) ||
                        e.Narration.Contains("SSCL For Outlet", StringComparison.OrdinalIgnoreCase) ||
                        e.Narration.Contains("VAT For Outlet", StringComparison.OrdinalIgnoreCase));

                    // Build reversal GL entries from actual transaction entries
                    diag.CorrectionEntries = entries.Select(e => new GlCorrectionEntry
                    {
                        AccountName = e.Narration.Trim(),
                        AccCode = e.AccCode,
                        // Reverse: original DR→CR, original CR→DR
                        DebitAmount = e.DrCr == "C" ? Math.Abs(e.Amount) : 0,
                        CreditAmount = e.DrCr == "D" ? Math.Abs(e.Amount) : 0,
                        Narration = $"Reverse {txnNo}: {e.Narration.Trim()}",
                    }).ToList();

                    if (hasRebate && hasTaxCorrection)
                    {
                        var rebateAmount = entries.Where(e => e.Narration.Contains("Rebate", StringComparison.OrdinalIgnoreCase) && !e.Narration.Contains("SC For") && !e.Narration.Contains("SSCL For") && !e.Narration.Contains("VAT For"))
                            .Sum(e => e.Amount);
                        var scAmount = entries.Where(e => e.Narration.StartsWith("SC For", StringComparison.OrdinalIgnoreCase)).Sum(e => e.Amount);
                        var ssclAmount = entries.Where(e => e.Narration.StartsWith("SSCL For", StringComparison.OrdinalIgnoreCase)).Sum(e => e.Amount);
                        var vatAmount = entries.Where(e => e.Narration.StartsWith("VAT For", StringComparison.OrdinalIgnoreCase)).Sum(e => e.Amount);

                        diag.Severity = "error";
                        diag.Diagnosis = $"Manual rebate posting created {daysAfter} days after business date (posted {postedDate:yyyy-MM-dd HH:mm}). " +
                            $"Contains rebate entry ({rebateAmount:N2}) with tax components: SC={scAmount:N2}, SSCL={ssclAmount:N2}, VAT={vatAmount:N2}. " +
                            $"Room Sale DR={roomSaleAmount:N2} debits the guest ledger by this amount.";
                        diag.Impact = $"This adds {roomSaleAmount:N2} extra to guest ledger Room Sale. " +
                            $"The GL total becomes {breakUpGrandTotal + roomSaleAmount:N2} instead of expected {breakUpGrandTotal:N2}. " +
                            $"Guest ledger closing balance is overstated by {roomSaleAmount:N2}.";
                        diag.CorrectionAction = $"REVERSE this transaction (TxnNo: {txnNo}) in eFinancials Accounting module. " +
                            $"If the rebate was legitimate, re-post it through the correct front-office process (not as a manual GL entry) " +
                            $"so it flows through the night audit and BreakUp table correctly.";
                    }
                    else if (hasRebate)
                    {
                        diag.Severity = "error";
                        diag.Diagnosis = $"Manual rebate entry posted {daysAfter} days after business date ({postedDate:yyyy-MM-dd HH:mm}). " +
                            $"Room Sale DR={roomSaleAmount:N2}.";
                        diag.Impact = $"Guest ledger overstated by {roomSaleAmount:N2}. This rebate was not processed through night audit.";
                        diag.CorrectionAction = $"Reverse TxnNo {txnNo} in eFinancials. Re-process the rebate through front-office if needed.";
                    }
                    else
                    {
                        diag.Severity = "error";
                        diag.Diagnosis = $"Manual GL entry posted {daysAfter} days after business date ({postedDate:yyyy-MM-dd HH:mm}). " +
                            $"Room Sale DR={roomSaleAmount:N2}. {entries.Count} entries total.";
                        diag.Impact = $"Guest ledger overstated by {roomSaleAmount:N2}. This entry bypassed the front-office posting process.";
                        diag.CorrectionAction = $"Investigate why this manual entry was created. Reverse TxnNo {txnNo} if it's a duplicate or error. " +
                            $"If legitimate, ensure the front-office records are updated to match.";
                    }
                }
                else
                {
                    diag.Severity = "warning";
                    diag.Diagnosis = $"Unknown transaction type (prefix: {prefix}). Posted {postedDate:yyyy-MM-dd HH:mm}, " +
                        $"{daysAfter} days after business date. Room Sale={roomSaleAmount:N2}.";
                    diag.Impact = "Unable to determine impact without knowing the transaction source.";
                    diag.CorrectionAction = "Manually review this transaction in eFinancials Accounting module.";
                }

                return diag;
            })
            .OrderBy(d => d.PostedDate)
            .ToList();

        // 6. Missing folio nights
        var missingNights = (await SqlMapper.QueryAsync<MissingFolioNight>(conn,
            @"SELECT D.ReservationHeaderId, H.ReservationNo, ISNULL(R.RoomCode, 'N/A') AS RoomNo,
                     '' AS GuestName, 1 AS HasReservationNight, 0 AS HasFolioCharge,
                     'Reservation has night but NO BreakUp row - room revenue missing' AS Issue
              FROM InHouseReservationDetails D WITH(NOLOCK)
              INNER JOIN InhouseReservationHeaders H WITH(NOLOCK) ON D.ReservationHeaderId = H.Id AND H.PropertyId = @PropertyId
              LEFT JOIN RoomDetails R WITH(NOLOCK) ON D.RoomId = R.Id
              WHERE D.ReservationDate >= @DateFrom AND D.ReservationDate < @DateTo
              AND D.ReservationHeaderId NOT IN (
                  SELECT DISTINCT ReservationHeaderId FROM FolioWisePostingBreakUp WITH(NOLOCK)
                  WHERE [Date] = @DateFrom AND PropertyId = @PropertyId
              )",
            new { PropertyId = propertyId, DateFrom = date, DateTo = dateEnd },
            commandTimeout: 30)).ToList();

        // 9. Build correction suggestions based on all findings
        var correctionSuggestions = new List<CorrectionSuggestion>();

        // Check for manual GL entries
        var manualDiags = transactionDiagnoses.Where(d => d.Severity == "error").ToList();
        foreach (var md in manualDiags)
        {
            correctionSuggestions.Add(new CorrectionSuggestion
            {
                RootCause = "GL Manual Entry",
                Severity = "error",
                Description = $"Transaction {md.TxnNo} is a manual GL entry posted {md.DaysAfterBusinessDate} days after business date. " +
                    $"This entry ({md.RoomSaleAmount:N2}) was posted directly to eFinancials, bypassing the Front Office night audit process. " +
                    $"BreakUp table and Folio records do NOT contain this amount, so GL is overstated.",
                Steps = new List<string>
                {
                    $"1. REVERSE TxnNo {md.TxnNo} in eFinancials Accounting → Journal Entry → Reversal",
                    "2. Use the suggested reversal journal entries below (swap DR/CR of original)",
                    "3. If the rebate was legitimate, process it through Front Office: Reservations → Folio → Post Rebate",
                    "4. Run Night Audit to recalculate BreakUp table and post correct GL entries automatically",
                    "5. Verify: GL Room Sale should then match BreakUp + Tax total"
                },
                JournalEntries = md.CorrectionEntries,
            });
        }

        // Check for BreakUp vs Folio mismatches (FO data issue)
        var folioDiffs = roomCategoryComparisons.Where(r => r.HasMismatch).ToList();
        if (folioDiffs.Count > 0)
        {
            var totalFolioDiff = folioDiffs.Sum(f => f.Diff_Total);
            correctionSuggestions.Add(new CorrectionSuggestion
            {
                RootCause = "Front Office Data Mismatch",
                Severity = "warning",
                Description = $"BreakUp table does not match Folio records for {folioDiffs.Count} room category(s). " +
                    $"Total difference: {totalFolioDiff:N2}. This means the BreakUp calculation is wrong, " +
                    $"and since GL is posted FROM BreakUp, the GL amount is also incorrect.",
                Steps = new List<string>
                {
                    "1. Check FolioDetails for the affected room categories — verify charge amounts are correct",
                    "2. If Folio is correct but BreakUp is wrong: rerun BreakUp calculation (DayEnd_CompleteDayEnd or BreakUp_ByDate SP)",
                    "3. If Folio is wrong: correct the folio posting in Front Office, then rerun BreakUp",
                    "4. After BreakUp is corrected, the GL entries need to be reversed and reposted via night audit",
                    $"5. Affected categories: {string.Join(", ", folioDiffs.Select(f => f.RoomCategory))}"
                },
            });
        }

        // Check for missing nights
        if (missingNights.Count > 0)
        {
            correctionSuggestions.Add(new CorrectionSuggestion
            {
                RootCause = "Missing BreakUp Rows",
                Severity = "warning",
                Description = $"{missingNights.Count} reservation(s) have active nights but NO BreakUp row. " +
                    $"Room revenue for these reservations is missing from both BreakUp and GL.",
                Steps = new List<string>
                {
                    "1. Check if these reservations were checked in after night audit ran",
                    "2. Rerun BreakUp calculation for the affected date to include missing reservations",
                    "3. After BreakUp is corrected, repost GL entries for this date"
                },
            });
        }

        return new GlDeepAnalysisResponse
        {
            PropertyId = propertyId,
            Date = businessDate.ToString("yyyy-MM-dd"),
            CategoryComparisons = categoryComparisons,
            BreakUpCategories = breakUpCategories,
            BreakUpTaxes = breakUpTaxes,
            GlTaxes = glTaxes,
            CategoryTaxComparisons = categoryTaxComparisons,
            RoomCategoryComparisons = roomCategoryComparisons,
            NarrationComparisons = narrationComparisons,
            GlUnmatchedEntries = glUnmatchedEntries,
            TransactionDiagnoses = transactionDiagnoses,
            CorrectionSuggestions = correctionSuggestions,
            MissingNights = missingNights
        };
    }

    private class GlDetailRow
    {
        public string TxnNo { get; set; } = string.Empty;
        public string Narration { get; set; } = string.Empty;
        public string AccCode { get; set; } = string.Empty;
        public string DrCr { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime SysDate { get; set; }
    }
}
