using Dapper;
using GuestLedger.Domain.Entities;
using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public class ExtraVsFolioRepository : IExtraVsFolioRepository
{
    private readonly HotelDbContext _db;
    private readonly ILogger<ExtraVsFolioRepository> _logger;

    public ExtraVsFolioRepository(HotelDbContext db, ILogger<ExtraVsFolioRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<ExtraPostingVsFolioComparison>> CompareExtraVsFolioAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default)
    {
        _logger.LogInformation("Comparing Extra vs Folio for PropertyId={PropertyId}, Date={Date}", propertyId, businessDate);

        var date = businessDate.ToDateTime(TimeOnly.MinValue);
        var dateEnd = date.AddDays(1);

        // 1. Load ALL ExtraPostingDetails for this date (Dapper — safe from type issues)
        var conn0 = _db.Database.GetDbConnection();
        var extraPostings = (await SqlMapper.QueryAsync<EpRow>(conn0,
            @"SELECT Id, ISNULL(OriginalReservationHeaderId, ReservationHeaderId) AS ResId,
                     DocumentNo, RefDocNo, ChargeAmount, ISNULL(OrginalAmount, 0) AS OrginalAmount,
                     DRCR, IsBillToRoom
              FROM ExtraPostingDetails WITH(NOLOCK)
              WHERE PropertyId = @PropertyId AND ChargeDate >= @DateFrom AND ChargeDate < @DateTo",
            new { PropertyId = propertyId, DateFrom = date, DateTo = dateEnd },
            commandTimeout: 30)).ToList();

        if (extraPostings.Count == 0) return new();

        var epIds = extraPostings.Select(e => e.Id).ToList();
        var docNos = extraPostings.Select(e => e.DocumentNo).Distinct().ToList();

        // 2. Load ExtraPostingDetailWiseTaxes (Dapper — avoids EF type casting issues)
        var conn = _db.Database.GetDbConnection();
        var epTaxRows = await SqlMapper.QueryAsync<(int ExtraPostingDetailId, decimal Amount)>(conn,
            @"SELECT CAST(ExtraPostingDetailId AS INT) AS ExtraPostingDetailId, ISNULL(SUM(Amount), 0) AS Amount
              FROM ExtraPostingDetailWiseTaxes WITH(NOLOCK)
              WHERE ExtraPostingDetailId IN @Ids
              GROUP BY ExtraPostingDetailId",
            new { Ids = epIds }, commandTimeout: 30);

        var epTaxByEpId = epTaxRows.ToDictionary(r => r.ExtraPostingDetailId, r => r.Amount);

        // 3. Load FolioDetails + FolioDetailsHistory matching by RefDocNo = DocumentNo
        var folioEntries = await _db.FolioDetails
            .Where(f => docNos.Contains(f.RefDocNo) && f.ChargeDate >= date && f.ChargeDate < dateEnd)
            .Select(f => new { f.RefDocNo, f.FolioDetailId, f.ChargeAmount, f.DRCR })
            .ToListAsync(ct);

        var folioHistoryEntries = await _db.FolioDetailsHistory
            .Where(f => docNos.Contains(f.RefDocNo) && f.ChargeDate >= date && f.ChargeDate < dateEnd)
            .Select(f => new { f.RefDocNo, f.FolioDetailId, f.ChargeAmount, f.DRCR })
            .ToListAsync(ct);

        var allFolioEntries = folioEntries
            .Concat(folioHistoryEntries)
            .ToList();

        // 4. Load FoliowiseTaxDetails (Dapper — avoids EF type casting)
        var folioDetailIds = allFolioEntries.Select(f => f.FolioDetailId).Distinct().ToList();

        var folioTaxByDetailId = new Dictionary<long, decimal>();
        if (folioDetailIds.Count > 0)
        {
            var taxRows = await SqlMapper.QueryAsync<(long FolioDetailId, decimal TaxTotal)>(conn,
                @"SELECT CAST(FolioDetailID AS BIGINT) AS FolioDetailId, ISNULL(SUM(Amount), 0) AS TaxTotal
                  FROM (
                      SELECT FolioDetailID, Amount FROM FoliowiseTaxDetails WITH(NOLOCK) WHERE FolioDetailID IN @Ids
                      UNION ALL
                      SELECT FolioDetailID, Amount FROM FoliowiseTaxDetailsHistory WITH(NOLOCK) WHERE FolioDetailID IN @Ids
                  ) X GROUP BY FolioDetailID",
                new { Ids = folioDetailIds }, commandTimeout: 30);

            folioTaxByDetailId = taxRows.ToDictionary(r => r.FolioDetailId, r => r.TaxTotal);
        }

        // 5. Group folio by DocumentNo (RefDocNo)
        var folioByDocNo = allFolioEntries.GroupBy(f => f.RefDocNo).ToDictionary(
            g => g.Key,
            g => new
            {
                Count = g.Count(),
                ChargeTotal = g.Sum(f => f.ChargeAmount ?? 0),
                TaxTotal = g.Sum(f => folioTaxByDetailId.GetValueOrDefault(f.FolioDetailId, 0)),
                DRCR = g.First().DRCR
            });

        // 6. Pre-load reservation details
        var resIds = extraPostings.Select(e => e.ResId).Distinct().ToList();
        var rooms = await _db.RoomDetails
            .Where(r => r.PropertyId == propertyId)
            .ToDictionaryAsync(r => r.Id, r => r.RoomCode ?? "N/A", ct);

        var headers = (await _db.InhouseReservationHeaders
            .Where(h => resIds.Contains(h.Id) && h.PropertyId == propertyId)
            .ToDictionaryAsync(h => h.Id, h => h.ReservationNo, ct))
            .Concat(await _db.CheckedOutReservationHeaders
                .Where(h => resIds.Contains(h.Id) && h.PropertyId == propertyId)
                .ToDictionaryAsync(h => h.Id, h => h.ReservationNo, ct))
            .GroupBy(kv => kv.Key)
            .ToDictionary(g => g.Key, g => g.First().Value);

        var inhouseRooms = (await _db.InHouseReservationDetails.Where(d => resIds.Contains(d.ReservationHeaderId)).ToListAsync(ct))
            .GroupBy(d => d.ReservationHeaderId).ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.ReservationDate).First().RoomId);
        var coRooms = (await _db.CheckedOutReservationDetails.Where(d => resIds.Contains(d.ReservationHeaderId)).ToListAsync(ct))
            .GroupBy(d => d.ReservationHeaderId).ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.ReservationDate).First().RoomId);

        // 7. Build comparison per extra posting
        var results = new List<ExtraPostingVsFolioComparison>();

        foreach (var ep in extraPostings)
        {
            folioByDocNo.TryGetValue(ep.DocumentNo, out var folio);
            var roomId = inhouseRooms.GetValueOrDefault(ep.ResId, coRooms.GetValueOrDefault(ep.ResId, 0));

            results.Add(new ExtraPostingVsFolioComparison
            {
                DocumentNo = ep.DocumentNo,
                RefDocNo = ep.RefDocNo,
                ReservationHeaderId = ep.ResId,
                ReservationNo = headers.GetValueOrDefault(ep.ResId, "N/A"),
                RoomNo = roomId > 0 ? rooms.GetValueOrDefault(roomId, "N/A") : "N/A",
                DRCR = ep.DRCR,
                IsBillToRoom = ep.IsBillToRoom,
                EP_ChargeAmount = ep.ChargeAmount,
                EP_OrginalAmount = ep.OrginalAmount,
                EP_TaxAmount = epTaxByEpId.GetValueOrDefault(ep.Id, 0),
                Folio_ChargeAmount = folio?.ChargeTotal ?? 0,
                Folio_TaxAmount = folio?.TaxTotal ?? 0,
                Folio_EntryCount = folio?.Count ?? 0,
                Folio_DRCR = folio?.DRCR,
            });
        }

        // 8. Check for orphan folio entries (in folio but no extra posting)
        var epDocNos = extraPostings.Select(e => e.DocumentNo).ToHashSet();
        foreach (var kv in folioByDocNo.Where(kv => !epDocNos.Contains(kv.Key)))
        {
            results.Add(new ExtraPostingVsFolioComparison
            {
                DocumentNo = kv.Key,
                Folio_ChargeAmount = kv.Value.ChargeTotal,
                Folio_TaxAmount = kv.Value.TaxTotal,
                Folio_EntryCount = kv.Value.Count,
                Folio_DRCR = kv.Value.DRCR,
            });
        }

        return results.Where(r => r.HasAnyIssue)
            .OrderByDescending(r => r.IsDuplicateInFolio)
            .ThenByDescending(r => r.IsMissingInFolio)
            .ThenByDescending(r => Math.Abs(r.Diff_TotalAmount))
            .ToList();
    }

    private class EpRow
    {
        public int Id { get; set; }
        public int ResId { get; set; }
        public string DocumentNo { get; set; } = string.Empty;
        public string? RefDocNo { get; set; }
        public decimal ChargeAmount { get; set; }
        public decimal OrginalAmount { get; set; }
        public string DRCR { get; set; } = string.Empty;
        public bool IsBillToRoom { get; set; }
    }
}
