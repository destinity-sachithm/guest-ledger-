using GuestLedger.Domain.Entities;
using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public class ExtraPostingRepository : IExtraPostingRepository
{
    private readonly HotelDbContext _db;
    private readonly ILogger<ExtraPostingRepository> _logger;

    public ExtraPostingRepository(HotelDbContext db, ILogger<ExtraPostingRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<ReservationExtraPostingComparison>> CompareExtraPostingsAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default)
    {
        _logger.LogInformation("Comparing extra postings for PropertyId={PropertyId}, Date={Date}", propertyId, businessDate);

        var date = businessDate.ToDateTime(TimeOnly.MinValue);
        var dateEnd = date.AddDays(1);
        long propId = propertyId;

        // 1. Pre-load charge codes by RevenueType
        var allCodes = await _db.ChargeCodes
            .Where(c => c.RevenueType != null)
            .ToListAsync(ct);

        var fnbCodeIds = allCodes.Where(c => c.RevenueType == "F").Select(c => c.Id).ToHashSet();
        var extraCodeIds = allCodes.Where(c => c.RevenueType == "E").Select(c => c.Id).ToHashSet();
        var discountCodeIds = allCodes.Where(c => c.RevenueType == "D").Select(c => c.Id).ToHashSet();
        var advanceCodeIds = allCodes.Where(c => c.RevenueType == "A").Select(c => c.Id).ToHashSet();

        // 2. FO Side: Load full entities, group in C#
        List<Domain.SourceEntities.ExtraPostingDetailEntity> foRaw;
        try
        {
            foRaw = await _db.ExtraPostingDetails
                .Where(e => e.PropertyId == propId && e.ChargeDate >= date && e.ChargeDate < dateEnd)
                .ToListAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load ExtraPostingDetails");
            throw new Exception("ExtraPostingDetails query failed: " + ex.Message, ex);
        }

        var foData = foRaw
            .GroupBy(e => e.OriginalReservationHeaderId ?? e.ReservationHeaderId)
            .ToDictionary(g => g.Key, g => AggregateExtras(g.ToList(), fnbCodeIds, extraCodeIds, discountCodeIds, advanceCodeIds));

        // 3. GL Side: Use Dapper raw SQL to avoid EF Core type mapping issues
        //    (DayEnd_Gl_ExtraPostingDetails has mixed INT/BIGINT columns)
        var glRows = await Dapper.SqlMapper.QueryAsync<GlExtraRow>(
            _db.Database.GetDbConnection(),
            @"SELECT CAST(ReservationHeaderId AS INT) AS ReservationHeaderId,
                     CAST(ChargeCodeId AS INT) AS ChargeCodeId,
                     ChargeAmount, DRCR, IsBillToRoom, IsRebate
              FROM DayEnd_Gl_ExtraPostingDetails WITH(NOLOCK)
              WHERE PropertyId = @PropertyId
                AND ChargeDate >= @DateFrom AND ChargeDate < @DateTo",
            new { PropertyId = propertyId, DateFrom = date, DateTo = dateEnd },
            commandTimeout: 30);

        var glData = glRows
            .GroupBy(e => e.ReservationHeaderId)
            .ToDictionary(g => g.Key, g =>
            {
                var list = g.ToList();
                return new ExtraData(
                    FnB: list.Where(r => fnbCodeIds.Contains(r.ChargeCodeId) && r.ChargeAmount >= 0 && !r.IsRebate).Sum(r => r.ChargeAmount),
                    ExtraRev: list.Where(r => extraCodeIds.Contains(r.ChargeCodeId) && r.DRCR == "D" && r.IsBillToRoom && r.ChargeAmount >= 0).Sum(r => r.ChargeAmount),
                    Discount: list.Where(r => discountCodeIds.Contains(r.ChargeCodeId)).Sum(r => r.ChargeAmount),
                    Rebates: list.Where(r => r.IsRebate).Sum(r => r.ChargeAmount),
                    Advance: list.Where(r => advanceCodeIds.Contains(r.ChargeCodeId) && r.DRCR == "C").Sum(r => r.ChargeAmount),
                    AdvanceRefund: list.Where(r => advanceCodeIds.Contains(r.ChargeCodeId) && r.DRCR == "D").Sum(r => r.ChargeAmount)
                );
            });

        // 4. Get reservation details
        var allResIds = foData.Keys.Union(glData.Keys).ToList();
        var resDetails = await GetReservationDetailsAsync(propertyId, allResIds, ct);

        // 5. Merge
        var results = new List<ReservationExtraPostingComparison>();
        foreach (var resId in allResIds)
        {
            foData.TryGetValue(resId, out var fo);
            glData.TryGetValue(resId, out var gl);
            resDetails.TryGetValue(resId, out var detail);

            var row = new ReservationExtraPostingComparison
            {
                ReservationHeaderId = resId,
                ReservationNo = detail.resNo,
                RoomNo = detail.roomNo,
                GuestName = detail.guestName,
                FO_FnB = fo?.FnB ?? 0, FO_ExtraRev = fo?.ExtraRev ?? 0,
                FO_Discount = fo?.Discount ?? 0, FO_Rebates = fo?.Rebates ?? 0,
                FO_Advance = fo?.Advance ?? 0, FO_AdvanceRefund = fo?.AdvanceRefund ?? 0,
                GL_FnB = gl?.FnB ?? 0, GL_ExtraRev = gl?.ExtraRev ?? 0,
                GL_Discount = gl?.Discount ?? 0, GL_Rebates = gl?.Rebates ?? 0,
                GL_Advance = gl?.Advance ?? 0, GL_AdvanceRefund = gl?.AdvanceRefund ?? 0,
            };
            row.FO_Total = row.FO_FnB + row.FO_ExtraRev + row.FO_Discount + row.FO_Rebates + row.FO_Advance + row.FO_AdvanceRefund;
            row.GL_Total = row.GL_FnB + row.GL_ExtraRev + row.GL_Discount + row.GL_Rebates + row.GL_Advance + row.GL_AdvanceRefund;
            results.Add(row);
        }

        return results.OrderByDescending(r => r.HasMismatch).ThenBy(r => r.ReservationNo).ToList();
    }

    private record ExtraData(decimal FnB, decimal ExtraRev, decimal Discount, decimal Rebates, decimal Advance, decimal AdvanceRefund);

    private class GlExtraRow
    {
        public int ReservationHeaderId { get; set; }
        public int ChargeCodeId { get; set; }
        public decimal ChargeAmount { get; set; }
        public string DRCR { get; set; } = string.Empty;
        public bool IsBillToRoom { get; set; }
        public bool IsRebate { get; set; }
    }

    private static ExtraData AggregateExtras(
        List<Domain.SourceEntities.ExtraPostingDetailEntity> rows,
        HashSet<int> fnb, HashSet<int> extra, HashSet<int> discount, HashSet<int> advance)
    {
        return new ExtraData(
            FnB: rows.Where(r => fnb.Contains(r.ChargeCodeId) && r.ChargeAmount >= 0 && !r.IsRebate).Sum(r => r.ChargeAmount),
            ExtraRev: rows.Where(r => extra.Contains(r.ChargeCodeId) && r.DRCR == "D" && r.IsBillToRoom && r.ChargeAmount >= 0).Sum(r => r.ChargeAmount),
            Discount: rows.Where(r => discount.Contains(r.ChargeCodeId)).Sum(r => r.ChargeAmount),
            Rebates: rows.Where(r => r.IsRebate).Sum(r => r.ChargeAmount),
            Advance: rows.Where(r => advance.Contains(r.ChargeCodeId) && r.DRCR == "C").Sum(r => r.ChargeAmount),
            AdvanceRefund: rows.Where(r => advance.Contains(r.ChargeCodeId) && r.DRCR == "D").Sum(r => r.ChargeAmount)
        );
    }

    private static ExtraData AggregateGlExtras(
        List<Domain.SourceEntities.DayEndGlExtraPostingDetailEntity> rows,
        HashSet<int> fnb, HashSet<int> extra, HashSet<int> discount, HashSet<int> advance)
    {
        // GL table has long ChargeCodeId — cast to int for comparison
        return new ExtraData(
            FnB: rows.Where(r => fnb.Contains((int)r.ChargeCodeId) && r.ChargeAmount >= 0 && !r.IsRebate).Sum(r => r.ChargeAmount),
            ExtraRev: rows.Where(r => extra.Contains((int)r.ChargeCodeId) && r.DRCR == "D" && r.IsBillToRoom && r.ChargeAmount >= 0).Sum(r => r.ChargeAmount),
            Discount: rows.Where(r => discount.Contains((int)r.ChargeCodeId)).Sum(r => r.ChargeAmount),
            Rebates: rows.Where(r => r.IsRebate).Sum(r => r.ChargeAmount),
            Advance: rows.Where(r => advance.Contains((int)r.ChargeCodeId) && r.DRCR == "C").Sum(r => r.ChargeAmount),
            AdvanceRefund: rows.Where(r => advance.Contains((int)r.ChargeCodeId) && r.DRCR == "D").Sum(r => r.ChargeAmount)
        );
    }

    private async Task<Dictionary<int, (string resNo, string roomNo, string guestName)>> GetReservationDetailsAsync(
        int propertyId, List<int> resIds, CancellationToken ct)
    {
        if (resIds.Count == 0) return new();

        // Pre-load rooms for this property
        var rooms = await _db.RoomDetails
            .Where(r => r.PropertyId == propertyId)
            .ToDictionaryAsync(r => r.Id, r => r.RoomCode ?? "N/A", ct);

        // Latest room per inhouse reservation
        var inhouseRoomList = await _db.InHouseReservationDetails
            .Where(d => resIds.Contains(d.ReservationHeaderId))
            .ToListAsync(ct);

        var inhouseRooms = inhouseRoomList
            .GroupBy(d => d.ReservationHeaderId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.ReservationDate).First().RoomId);

        // Latest room per checked-out reservation
        var coRoomList = await _db.CheckedOutReservationDetails
            .Where(d => resIds.Contains(d.ReservationHeaderId))
            .ToListAsync(ct);

        var coRooms = coRoomList
            .GroupBy(d => d.ReservationHeaderId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.ReservationDate).First().RoomId);

        // Headers
        var inhouseHeaders = await _db.InhouseReservationHeaders
            .Where(h => resIds.Contains(h.Id) && h.PropertyId == propertyId)
            .ToDictionaryAsync(h => h.Id, h => h.ReservationNo, ct);

        var coHeaders = await _db.CheckedOutReservationHeaders
            .Where(h => resIds.Contains(h.Id) && h.PropertyId == propertyId)
            .ToDictionaryAsync(h => h.Id, h => h.ReservationNo, ct);

        // Guest names — load raw then group in C#
        var inhouseProfiles = await (
            from p in _db.InHouseReservationProfiles.Where(p => resIds.Contains(p.ReservationHeaderId) && p.PropertyId == propertyId)
            join g in _db.GuestProfiles on p.GuestProfileId equals g.Id
            join t in _db.GuestProfileTypes on p.GuestProfileTypeId equals t.Id
            where t.IsMainGuest
            select new { p.ReservationHeaderId, g.FirstName, g.LastName }
        ).ToListAsync(ct);

        var coProfiles = await (
            from p in _db.CheckedOutReservationProfiles.Where(p => resIds.Contains(p.ReservationHeaderId) && p.PropertyId == propertyId)
            join g in _db.GuestProfiles on p.GuestProfileId equals g.Id
            join t in _db.GuestProfileTypes on p.GuestProfileTypeId equals t.Id
            where t.IsMainGuest
            select new { p.ReservationHeaderId, g.FirstName, g.LastName }
        ).ToListAsync(ct);

        var guestNames = inhouseProfiles.Concat(coProfiles)
            .GroupBy(x => x.ReservationHeaderId)
            .ToDictionary(g => g.Key, g =>
            {
                var first = g.First();
                return ((first.FirstName ?? "") + " " + (first.LastName ?? "")).Trim();
            });

        // Merge
        return resIds.ToDictionary(id => id, id =>
        {
            var resNo = inhouseHeaders.GetValueOrDefault(id) ?? coHeaders.GetValueOrDefault(id) ?? "N/A";
            var roomId = inhouseRooms.GetValueOrDefault(id, coRooms.GetValueOrDefault(id, 0));
            var roomCode = roomId > 0 ? rooms.GetValueOrDefault(roomId, "N/A") : "N/A";
            var name = guestNames.GetValueOrDefault(id, "N/A");
            return (resNo, roomCode, name);
        });
    }
}
