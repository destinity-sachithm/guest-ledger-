using Dapper;
using GuestLedger.Domain.Entities;
using GuestLedger.Domain.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public class RoomRevenueRepository : IRoomRevenueRepository
{
    private readonly string _connectionString;
    private readonly ILogger<RoomRevenueRepository> _logger;

    public RoomRevenueRepository(IConfiguration configuration, ILogger<RoomRevenueRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("HotelResWeb")
            ?? throw new InvalidOperationException("Connection string 'HotelResWeb' not found.");
        _logger = logger;
    }

    public async Task<List<ReservationRoomRevenueComparison>> CompareRoomRevenueAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default)
    {
        _logger.LogInformation("Comparing room revenue for PropertyId={PropertyId}, Date={Date}", propertyId, businessDate);

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        var dateParam = businessDate.ToDateTime(TimeOnly.MinValue);
        var parameters = new { PropertyId = propertyId, BusinessDate = dateParam };

        // Step 1: Get room charge code IDs
        var roomChargeCodeIds = await GetRoomChargeCodeIdsAsync(conn, propertyId);
        if (roomChargeCodeIds.Count == 0)
        {
            _logger.LogWarning("No room charge codes found for PropertyId={PropertyId}", propertyId);
            return new List<ReservationRoomRevenueComparison>();
        }

        // Step 2: Get GL side (BreakUp + Tax) per reservation
        var glData = await GetBreakUpRevenueAsync(conn, propertyId, dateParam, roomChargeCodeIds);

        // Step 3: Get FO side (FolioDetails + Tax) per reservation
        var foData = await GetFolioRevenueAsync(conn, propertyId, dateParam, roomChargeCodeIds);

        // Step 4: Get reservation details (name, room)
        var allResIds = glData.Keys.Union(foData.Keys).ToList();
        var resDetails = await GetReservationDetailsAsync(conn, propertyId, allResIds);

        // Step 4b: Get tax breakdown per type per reservation (for mismatch diagnosis)
        var glTaxByType = (await conn.QueryAsync<(int ReservationHeaderId, string TaxType, decimal Amount)>(
            @"SELECT B.ReservationHeaderId, ISNULL(T.Name, 'Unknown') AS TaxType, ISNULL(SUM(B.Amount), 0) AS Amount
              FROM FolioWisePostingBreakUpWiseTax B WITH(NOLOCK)
              LEFT JOIN TaxTypes T WITH(NOLOCK) ON B.TaxTypeId = T.Id
              WHERE B.PropertyId = @PropertyId AND B.ChargeDate = @BusinessDate
                AND B.ChargeCodeId IN @ChargeCodeIds
              GROUP BY B.ReservationHeaderId, T.Name",
            new { PropertyId = propertyId, BusinessDate = dateParam, ChargeCodeIds = roomChargeCodeIds },
            commandTimeout: 30)).ToList();

        // FO tax per type: need FolioDetailIds per reservation first
        var foTaxByType = new List<(int ReservationHeaderId, string TaxType, decimal Amount)>();
        var folioDetailIdsByRes = (await conn.QueryAsync<(int ReservationHeaderId, long FolioDetailId)>(
            @"SELECT A.Id AS ReservationHeaderId, B.FolioDetailId
              FROM InhouseReservationHeaders A WITH(NOLOCK)
              INNER JOIN FolioDetails B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
              WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate AND B.ChargeCodeID IN @ChargeCodeIds
              UNION ALL
              SELECT A.Id, B.FolioDetailId
              FROM CheckedOutReservationHeaders A WITH(NOLOCK)
              INNER JOIN FolioDetails B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
              WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate AND B.ChargeCodeID IN @ChargeCodeIds
              UNION ALL
              SELECT A.Id, B.FolioDetailId
              FROM InhouseReservationHeaders A WITH(NOLOCK)
              INNER JOIN FolioDetailsHistory B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
              WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate AND B.ChargeCodeID IN @ChargeCodeIds
              UNION ALL
              SELECT A.Id, B.FolioDetailId
              FROM CheckedOutReservationHeaders A WITH(NOLOCK)
              INNER JOIN FolioDetailsHistory B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
              WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate AND B.ChargeCodeID IN @ChargeCodeIds",
            new { PropertyId = propertyId, BusinessDate = dateParam, ChargeCodeIds = roomChargeCodeIds },
            commandTimeout: 30)).ToList();

        if (folioDetailIdsByRes.Count > 0)
        {
            var allFolioDetailIds = folioDetailIdsByRes.Select(f => f.FolioDetailId).Distinct().ToList();
            var foTaxRaw = (await conn.QueryAsync<(long FolioDetailId, string TaxType, decimal Amount)>(
                @"SELECT FolioDetailId, ISNULL(TaxType, 'Unknown') AS TaxType, ISNULL(SUM(Amount), 0) AS Amount
                  FROM (
                      SELECT FolioDetailId, ISNULL(TD.TaxName, T.Name) AS TaxType, TD.Amount
                      FROM FoliowiseTaxDetails TD WITH(NOLOCK)
                      LEFT JOIN TaxTypes T WITH(NOLOCK) ON TD.TaxID = T.Id
                      WHERE TD.FolioDetailId IN @Ids
                      UNION ALL
                      SELECT FolioDetailId, T.Name AS TaxType, TD.Amount
                      FROM FoliowiseTaxDetailsHistory TD WITH(NOLOCK)
                      LEFT JOIN TaxTypes T WITH(NOLOCK) ON TD.TaxID = T.Id
                      WHERE TD.FolioDetailId IN @Ids
                  ) X GROUP BY FolioDetailId, TaxType",
                new { Ids = allFolioDetailIds }, commandTimeout: 30)).ToList();

            // Map FolioDetailId → ReservationHeaderId, then group
            var fdToRes = folioDetailIdsByRes.ToLookup(f => f.FolioDetailId, f => f.ReservationHeaderId);
            foreach (var row in foTaxRaw)
            {
                foreach (var resId in fdToRes[row.FolioDetailId].Distinct())
                {
                    foTaxByType.Add((resId, row.TaxType, row.Amount));
                }
            }
        }

        // Build tax type lookup per reservation
        var glTaxLookup = glTaxByType.ToLookup(r => r.ReservationHeaderId);
        var foTaxLookup = foTaxByType.GroupBy(r => (r.ReservationHeaderId, r.TaxType))
            .Select(g => (g.Key.ReservationHeaderId, g.Key.TaxType, Amount: g.Sum(r => r.Amount)))
            .ToLookup(r => r.ReservationHeaderId);

        // Step 4c: Check for room transfers on this date
        var transferResIds = (await conn.QueryAsync<int>(
            @"SELECT DISTINCT ISNULL(ReservationHeaderId, 0) AS ResId
              FROM Folio_TransferLog WITH(NOLOCK)
              WHERE PropertyId = @PropertyId AND HotelDate = @BusinessDate
              UNION
              SELECT DISTINCT ISNULL(TransferToReservationHeaderId, 0)
              FROM Folio_TransferLog WITH(NOLOCK)
              WHERE PropertyId = @PropertyId AND HotelDate = @BusinessDate",
            new { PropertyId = propertyId, BusinessDate = dateParam },
            commandTimeout: 10)).ToHashSet();

        // Step 5: Merge and build comparison
        var results = new List<ReservationRoomRevenueComparison>();
        foreach (var resId in allResIds)
        {
            glData.TryGetValue(resId, out var gl);
            foData.TryGetValue(resId, out var fo);
            resDetails.TryGetValue(resId, out var detail);

            // Build per-tax-type comparison for this reservation
            var glTaxTypes = glTaxLookup[resId].ToDictionary(r => r.TaxType, r => r.Amount);
            var foTaxTypes = foTaxLookup[resId].ToDictionary(r => r.TaxType, r => r.Amount);
            var allTaxTypes = glTaxTypes.Keys.Union(foTaxTypes.Keys).OrderBy(t => t).ToList();
            var taxBreakdown = allTaxTypes.Select(tt => new TaxTypeDetail
            {
                TaxType = tt,
                GlAmount = glTaxTypes.GetValueOrDefault(tt, 0),
                FoAmount = foTaxTypes.GetValueOrDefault(tt, 0),
            }).ToList();

            results.Add(new ReservationRoomRevenueComparison
            {
                ReservationHeaderId = resId,
                ReservationNo = detail?.ReservationNo ?? "N/A",
                RoomNo = detail?.RoomNo ?? "N/A",
                GuestName = detail?.GuestName ?? "N/A",
                GL_RoomCharge = gl?.Charge ?? 0,
                GL_RoomTax = gl?.Tax ?? 0,
                GL_BreakUpCount = gl?.Count ?? 0,
                FO_RoomCharge = fo?.Charge ?? 0,
                FO_RoomTax = fo?.Tax ?? 0,
                FO_FolioCount = fo?.Count ?? 0,
                HasRoomTransfer = transferResIds.Contains(resId),
                TaxBreakdown = taxBreakdown,
            });
        }

        // Sort: mismatches first, then by reservation no
        results = results
            .OrderByDescending(r => r.HasMismatch)
            .ThenBy(r => r.ReservationNo)
            .ToList();

        _logger.LogInformation("Room revenue comparison: {Total} reservations, {Mismatches} with mismatches",
            results.Count, results.Count(r => r.HasMismatch));

        return results;
    }

    // =============================================
    // Private helper methods — each does one query
    // =============================================

    private record RevenueData(decimal Charge, decimal Tax, int Count = 1);
    private record ResDetail(string ReservationNo, string RoomNo, string GuestName);

    /// <summary>
    /// Get room revenue charge code IDs.
    /// BreakUp uses ChargeCodeIds like 6 (Room), 8 (Food Allocation), 3 (Beverage Allocation).
    /// FolioDetails uses the same codes with IsDirectRoomPosting=1.
    /// We get ALL distinct ChargeCodeIds from BreakUp for this property as the definitive list.
    /// </summary>
    private async Task<List<int>> GetRoomChargeCodeIdsAsync(SqlConnection conn, int propertyId)
    {
        // Get all charge codes used in BreakUp for this property (definitive room revenue codes)
        var ids = (await conn.QueryAsync<int>(
            @"SELECT DISTINCT ChargeCodeId
              FROM FolioWisePostingBreakUp WITH(NOLOCK)
              WHERE PropertyId = @PropertyId
              AND ChargeCodeId IS NOT NULL",
            new { PropertyId = propertyId }, commandTimeout: 15)).ToList();

        // Fallback: if no BreakUp data, try ChargeCodes table then FOSettings
        if (ids.Count == 0)
        {
            ids = (await conn.QueryAsync<int>(
                "SELECT Id FROM ChargeCodes WITH(NOLOCK) WHERE RevenueType = 'R'",
                commandTimeout: 10)).ToList();
        }

        if (ids.Count == 0)
        {
            var fallbackId = await conn.QueryFirstOrDefaultAsync<int?>(
                "SELECT ISNULL(AccommodationChargeCodeId, 6) FROM FOSettings WITH(NOLOCK) WHERE PropertyId = @PropertyId",
                new { PropertyId = propertyId }, commandTimeout: 10);
            if (fallbackId.HasValue) ids.Add(fallbackId.Value);
        }

        return ids;
    }

    /// <summary>
    /// GL Side: FolioWisePostingBreakUp + FolioWisePostingBreakUpWiseTax
    /// </summary>
    private async Task<Dictionary<int, RevenueData>> GetBreakUpRevenueAsync(
        SqlConnection conn, int propertyId, DateTime date, List<int> chargeCodeIds)
    {
        const string chargeSql = @"
            SELECT ReservationHeaderId, ISNULL(SUM(Amount), 0) AS Total, COUNT(*) AS Cnt
            FROM FolioWisePostingBreakUp WITH(NOLOCK)
            WHERE PropertyId = @PropertyId AND [Date] = @BusinessDate
              AND ChargeCodeId IN @ChargeCodeIds
            GROUP BY ReservationHeaderId";

        const string taxSql = @"
            SELECT ReservationHeaderId, ISNULL(SUM(Amount), 0) AS Total
            FROM FolioWisePostingBreakUpWiseTax WITH(NOLOCK)
            WHERE PropertyId = @PropertyId AND ChargeDate = @BusinessDate
              AND ChargeCodeId IN @ChargeCodeIds
            GROUP BY ReservationHeaderId";

        var charges = (await conn.QueryAsync<(int ReservationHeaderId, decimal Total, int Cnt)>(
            chargeSql, new { PropertyId = propertyId, BusinessDate = date, ChargeCodeIds = chargeCodeIds },
            commandTimeout: 30)).ToDictionary(r => r.ReservationHeaderId, r => (r.Total, r.Cnt));

        var taxes = (await conn.QueryAsync<(int ReservationHeaderId, decimal Total)>(
            taxSql, new { PropertyId = propertyId, BusinessDate = date, ChargeCodeIds = chargeCodeIds },
            commandTimeout: 30)).ToDictionary(r => r.ReservationHeaderId, r => r.Total);

        var allIds = charges.Keys.Union(taxes.Keys);
        return allIds.ToDictionary(
            id => id,
            id => new RevenueData(
                charges.GetValueOrDefault(id, (0, 0)).Total,
                taxes.GetValueOrDefault(id, 0),
                charges.GetValueOrDefault(id, (0, 0)).Cnt));
    }

    /// <summary>
    /// FO Side: FolioDetails + FolioDetailsHistory joined with reservation headers,
    /// then FoliowiseTaxDetails + History for tax
    /// </summary>
    private async Task<Dictionary<int, RevenueData>> GetFolioRevenueAsync(
        SqlConnection conn, int propertyId, DateTime date, List<int> chargeCodeIds)
    {
        // Get all folio lines for room charges on this date
        const string folioLinesSql = @"
            SELECT A.Id AS ReservationHeaderId, B.FolioDetailId, B.ChargeAmount
            FROM InhouseReservationHeaders A WITH(NOLOCK)
            INNER JOIN FolioDetails B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
            WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
              AND B.ChargeCodeID IN @ChargeCodeIds

            UNION ALL

            SELECT A.Id, B.FolioDetailId, B.ChargeAmount
            FROM CheckedOutReservationHeaders A WITH(NOLOCK)
            INNER JOIN FolioDetails B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
            WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
              AND B.ChargeCodeID IN @ChargeCodeIds

            UNION ALL

            SELECT A.Id, B.FolioDetailId, B.ChargeAmount
            FROM InhouseReservationHeaders A WITH(NOLOCK)
            INNER JOIN FolioDetailsHistory B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
            WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
              AND B.ChargeCodeID IN @ChargeCodeIds

            UNION ALL

            SELECT A.Id, B.FolioDetailId, B.ChargeAmount
            FROM CheckedOutReservationHeaders A WITH(NOLOCK)
            INNER JOIN FolioDetailsHistory B WITH(NOLOCK) ON A.ReservationNo = B.RefDocNo
            WHERE A.PropertyId = @PropertyId AND CONVERT(DATE, B.ChargeDate) = @BusinessDate
              AND B.ChargeCodeID IN @ChargeCodeIds";

        var folioLines = (await conn.QueryAsync<(int ReservationHeaderId, long FolioDetailId, decimal ChargeAmount)>(
            folioLinesSql, new { PropertyId = propertyId, BusinessDate = date, ChargeCodeIds = chargeCodeIds },
            commandTimeout: 60)).ToList();

        if (folioLines.Count == 0)
            return new Dictionary<int, RevenueData>();

        // Charge totals + count per reservation
        var charges = folioLines
            .GroupBy(f => f.ReservationHeaderId)
            .ToDictionary(g => g.Key, g => (Total: g.Sum(f => f.ChargeAmount), Count: g.Count()));

        // Get tax for these folio detail IDs
        var folioDetailIds = folioLines.Select(f => f.FolioDetailId).Distinct().ToList();

        const string taxSql = @"
            SELECT FolioDetailId, ISNULL(SUM(Amount), 0) AS TaxAmount
            FROM (
                SELECT FolioDetailId, Amount FROM FoliowiseTaxDetails WITH(NOLOCK)
                WHERE FolioDetailId IN @FolioDetailIds
                UNION ALL
                SELECT FolioDetailId, Amount FROM FoliowiseTaxDetailsHistory WITH(NOLOCK)
                WHERE FolioDetailId IN @FolioDetailIds
            ) X
            GROUP BY FolioDetailId";

        var taxByFolioDetail = (await conn.QueryAsync<(long FolioDetailId, decimal TaxAmount)>(
            taxSql, new { FolioDetailIds = folioDetailIds },
            commandTimeout: 30)).ToDictionary(r => r.FolioDetailId, r => r.TaxAmount);

        // Sum tax per reservation
        var taxPerRes = folioLines
            .GroupBy(f => f.ReservationHeaderId)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(f => taxByFolioDetail.GetValueOrDefault(f.FolioDetailId, 0)));

        var allIds = charges.Keys.Union(taxPerRes.Keys);
        return allIds.ToDictionary(
            id => id,
            id => new RevenueData(
                charges.GetValueOrDefault(id, (0, 0)).Total,
                taxPerRes.GetValueOrDefault(id, 0),
                charges.GetValueOrDefault(id, (0, 0)).Count));
    }

    /// <summary>
    /// Get reservation details — pre-load rooms + guests in bulk, match in C#
    /// </summary>
    private async Task<Dictionary<int, ResDetail>> GetReservationDetailsAsync(
        SqlConnection conn, int propertyId, List<int> reservationIds)
    {
        if (reservationIds.Count == 0)
            return new Dictionary<int, ResDetail>();

        // 1. Pre-load ALL room details for this property (one query)
        var rooms = (await conn.QueryAsync<(int RoomId, string RoomCode)>(
            "SELECT Id AS RoomId, RoomCode FROM RoomDetails WITH(NOLOCK) WHERE PropertyId = @PropertyId",
            new { PropertyId = propertyId }, commandTimeout: 10))
            .ToDictionary(r => r.RoomId, r => r.RoomCode);

        // 2. Get latest RoomId per reservation (inhouse)
        var inhouseRoomMap = (await conn.QueryAsync<(int ReservationHeaderId, int RoomId)>(@"
            SELECT D.ReservationHeaderId, D.RoomId
            FROM (
                SELECT ReservationHeaderId, RoomId,
                       ROW_NUMBER() OVER (PARTITION BY ReservationHeaderId ORDER BY ReservationDate DESC) AS rn
                FROM InHouseReservationDetails WITH(NOLOCK)
                WHERE ReservationHeaderId IN @ReservationIds
            ) D WHERE D.rn = 1",
            new { ReservationIds = reservationIds }, commandTimeout: 15))
            .ToDictionary(r => r.ReservationHeaderId, r => r.RoomId);

        // 3. Get latest RoomId per reservation (checked out)
        var checkedOutRoomMap = (await conn.QueryAsync<(int ReservationHeaderId, int RoomId)>(@"
            SELECT D.ReservationHeaderId, D.RoomId
            FROM (
                SELECT ReservationHeaderId, RoomId,
                       ROW_NUMBER() OVER (PARTITION BY ReservationHeaderId ORDER BY ReservationDate DESC) AS rn
                FROM CheckedOutReservationDetails WITH(NOLOCK)
                WHERE ReservationHeaderId IN @ReservationIds
            ) D WHERE D.rn = 1",
            new { ReservationIds = reservationIds }, commandTimeout: 15))
            .ToDictionary(r => r.ReservationHeaderId, r => r.RoomId);

        // 4. Get reservation headers (inhouse + checked out)
        var headers = (await conn.QueryAsync<(int Id, string ReservationNo)>(@"
            SELECT Id, ReservationNo FROM InhouseReservationHeaders WITH(NOLOCK)
            WHERE Id IN @ReservationIds AND PropertyId = @PropertyId
            UNION
            SELECT Id, ReservationNo FROM CheckedOutReservationHeaders WITH(NOLOCK)
            WHERE Id IN @ReservationIds AND PropertyId = @PropertyId",
            new { ReservationIds = reservationIds, PropertyId = propertyId }, commandTimeout: 15))
            .ToDictionary(r => r.Id, r => r.ReservationNo);

        // 5. Get guest names (inhouse + checked out)
        var guestNames = (await conn.QueryAsync<(int ReservationHeaderId, string GuestName)>(@"
            SELECT P.ReservationHeaderId, ISNULL(G.FirstName+' ','')+ISNULL(G.LastName,'') AS GuestName
            FROM (
                SELECT ReservationHeaderId, GuestProfileId, GuestProfileTypeId
                FROM InHouseReservationProfiles WITH(NOLOCK)
                WHERE ReservationHeaderId IN @ReservationIds AND PropertyId = @PropertyId
                UNION ALL
                SELECT ReservationHeaderId, GuestProfileId, GuestProfileTypeId
                FROM CheckedOutReservationProfiles WITH(NOLOCK)
                WHERE ReservationHeaderId IN @ReservationIds AND PropertyId = @PropertyId
            ) P
            INNER JOIN GuestProfiles G WITH(NOLOCK) ON P.GuestProfileId = G.Id
            INNER JOIN GuestProfileTypes T WITH(NOLOCK) ON T.Id = P.GuestProfileTypeId
            WHERE T.IsMainGuest = 1",
            new { ReservationIds = reservationIds, PropertyId = propertyId }, commandTimeout: 15))
            .GroupBy(r => r.ReservationHeaderId)
            .ToDictionary(g => g.Key, g => g.First().GuestName);

        // 6. Merge in C# — no per-reservation SQL
        var result = new Dictionary<int, ResDetail>();
        foreach (var resId in reservationIds)
        {
            var resNo = headers.GetValueOrDefault(resId, "N/A");

            // Get room: try inhouse first, then checked out
            var roomId = inhouseRoomMap.GetValueOrDefault(resId,
                         checkedOutRoomMap.GetValueOrDefault(resId, 0));
            var roomCode = roomId > 0 ? rooms.GetValueOrDefault(roomId, "N/A") : "N/A";

            var guestName = guestNames.GetValueOrDefault(resId, "N/A");

            result[resId] = new ResDetail(resNo, roomCode, guestName);
        }

        return result;
    }
}
