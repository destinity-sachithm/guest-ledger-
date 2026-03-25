using Dapper;
using GuestLedger.Domain.Entities;
using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public class PosComparisonRepository : IPosComparisonRepository
{
    private readonly HotelDbContext _db;
    private readonly ILogger<PosComparisonRepository> _logger;

    public PosComparisonRepository(HotelDbContext db, ILogger<PosComparisonRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<PosToRoomComparison>> ComparePosToRoomAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default)
    {
        _logger.LogInformation("Comparing POS Bill To Room for PropertyId={PropertyId}, Date={Date}", propertyId, businessDate);

        var date = businessDate.ToDateTime(TimeOnly.MinValue);
        var dateEnd = date.AddDays(1);

        // 1. FO Side: ExtraPostingDetails where DocumentNoPrefix = 'RES' (POS bills)
        var foData = await _db.ExtraPostingDetails
            .Where(e => e.PropertyId == propertyId
                     && e.DocumentNoPrefix == "RES"
                     && e.ChargeDate >= date && e.ChargeDate < dateEnd)
            .GroupBy(e => e.RefDocNo)
            .Select(g => new { RefDocNo = g.Key, Amount = g.Sum(e => e.ChargeAmount) })
            .Where(g => g.Amount != 0)
            .ToListAsync(ct);

        var foDict = foData.ToDictionary(x => x.RefDocNo, x => x.Amount);

        // 2. POS Side: Categlog_vrV2..Paytrans (cross-database, use Dapper)
        var conn = _db.Database.GetDbConnection();
        var posData = (await SqlMapper.QueryAsync<PosRow>(conn,
            @"SELECT OrderNo, SUM(ActualAmt) AS Amount
              FROM [Categlog_vrV2]..Paytrans WITH(NOLOCK)
              WHERE OrderDate = @BusinessDate AND PayCode = 'BR' AND PropertyId = @PropertyId
              GROUP BY OrderNo
              HAVING SUM(ActualAmt) <> 0",
            new { BusinessDate = date, PropertyId = propertyId },
            commandTimeout: 30)).ToList();

        var posDict = posData.ToDictionary(x => x.OrderNo, x => x.Amount);

        // 3. Merge: all order numbers from both sides
        var allOrders = foDict.Keys.Union(posDict.Keys).OrderBy(o => o).ToList();

        var results = allOrders.Select(orderNo =>
        {
            posDict.TryGetValue(orderNo, out var posAmt);
            foDict.TryGetValue(orderNo, out var foAmt);
            return new PosToRoomComparison
            {
                OrderNo = orderNo,
                PosAmount = posAmt,
                FoAmount = foAmt
            };
        }).ToList();

        // Sort: mismatches first
        results = results
            .OrderByDescending(r => r.HasMismatch)
            .ThenBy(r => r.OrderNo)
            .ToList();

        _logger.LogInformation("POS comparison: {Total} orders, {Mismatches} with mismatches",
            results.Count, results.Count(r => r.HasMismatch));

        return results;
    }

    public async Task<PosOrderInvestigation> InvestigateOrderAsync(
        int propertyId, string orderNo, DateOnly businessDate, CancellationToken ct = default)
    {
        _logger.LogInformation("Investigating POS order {OrderNo} for PropertyId={PropertyId}", orderNo, propertyId);

        var date = businessDate.ToDateTime(TimeOnly.MinValue);
        var conn = _db.Database.GetDbConnection();

        // Get POS amount
        var posAmount = await SqlMapper.QueryFirstOrDefaultAsync<decimal?>(conn,
            @"SELECT SUM(ActualAmt) FROM [Categlog_vrV2]..Paytrans WITH(NOLOCK)
              WHERE OrderNo = @OrderNo AND PayCode = 'BR' AND PropertyId = @PropertyId",
            new { OrderNo = orderNo, PropertyId = propertyId }, commandTimeout: 10) ?? 0;

        // Get FO amount
        var foAmount = await _db.ExtraPostingDetails
            .Where(e => e.PropertyId == propertyId && e.RefDocNo == orderNo
                     && e.DocumentNoPrefix == "RES" && e.ChargeDate >= date && e.ChargeDate < date.AddDays(1))
            .SumAsync(e => (decimal?)e.ChargeAmount, ct) ?? 0;

        // 1. Check VoidExtraPostingDetails (was it voided in FO?)
        var foVoid = await _db.VoidExtraPostingDetails
            .Where(v => v.PropertyId == propertyId && v.RefDocNo == orderNo)
            .OrderByDescending(v => v.CreatedDate)
            .FirstOrDefaultAsync(ct);

        // 2. Check void request log
        // Need to find the DocumentNo from ExtraPostingDetails for this order
        var epDocNo = await _db.ExtraPostingDetails
            .Where(e => e.PropertyId == propertyId && e.RefDocNo == orderNo && e.DocumentNoPrefix == "RES")
            .Select(e => e.DocumentNo)
            .FirstOrDefaultAsync(ct);

        // Also check VoidExtraPostingDetails for DocumentNo
        var voidEpDocNo = await _db.VoidExtraPostingDetails
            .Where(v => v.PropertyId == propertyId && v.RefDocNo == orderNo)
            .Select(v => v.DocumentNo)
            .FirstOrDefaultAsync(ct);

        var docNoToCheck = epDocNo ?? voidEpDocNo;

        Domain.SourceEntities.VoidRequestLogEntity? voidRequest = null;
        if (docNoToCheck != null)
        {
            voidRequest = await _db.VoidRequestLogs
                .Where(v => v.PropertyId == propertyId && v.DocumentNumber == docNoToCheck)
                .OrderByDescending(v => v.TxnDateTime)
                .FirstOrDefaultAsync(ct);
        }

        // 3. Check POS VoidBillHeader (Dapper — cross-database)
        var posVoidExists = await SqlMapper.QueryFirstOrDefaultAsync<int?>(conn,
            @"SELECT 1 FROM [Categlog_vrV2]..VoidBillHeader WITH(NOLOCK)
              WHERE OrderNo = @OrderNo AND PropertyId = @PropertyId",
            new { OrderNo = orderNo, PropertyId = propertyId }, commandTimeout: 10);

        // 4. Check POS BillHeader (is bill still active? + get bill total)
        var posBillActive = await SqlMapper.QueryFirstOrDefaultAsync<int?>(conn,
            @"SELECT 1 FROM [Categlog_vrV2]..BillHeader WITH(NOLOCK)
              WHERE OrderNo = @OrderNo AND PropertyId = @PropertyId",
            new { OrderNo = orderNo, PropertyId = propertyId }, commandTimeout: 10);

        // Get bill total from sum of ALL Paytrans entries (all pay codes)
        var posBillTotal = await SqlMapper.QueryFirstOrDefaultAsync<decimal?>(conn,
            @"SELECT SUM(ActualAmt) FROM [Categlog_vrV2]..Paytrans WITH(NOLOCK)
              WHERE OrderNo = @OrderNo AND PropertyId = @PropertyId",
            new { OrderNo = orderNo, PropertyId = propertyId }, commandTimeout: 10) ?? 0;

        // 5. Get payment breakdown from Paytrans (Bill To Room vs Other payments)
        var billToRoomAmount = await SqlMapper.QueryFirstOrDefaultAsync<decimal?>(conn,
            @"SELECT SUM(ActualAmt) FROM [Categlog_vrV2]..Paytrans WITH(NOLOCK)
              WHERE OrderNo = @OrderNo AND PayCode = 'BR' AND PropertyId = @PropertyId",
            new { OrderNo = orderNo, PropertyId = propertyId }, commandTimeout: 10) ?? 0;

        var otherPayments = await SqlMapper.QueryFirstOrDefaultAsync<decimal?>(conn,
            @"SELECT SUM(ActualAmt) FROM [Categlog_vrV2]..Paytrans WITH(NOLOCK)
              WHERE OrderNo = @OrderNo AND PayCode <> 'BR' AND PropertyId = @PropertyId",
            new { OrderNo = orderNo, PropertyId = propertyId }, commandTimeout: 10) ?? 0;

        return new PosOrderInvestigation
        {
            OrderNo = orderNo,
            PosAmount = posAmount,
            FoAmount = foAmount,
            IsVoidedInFo = foVoid != null,
            FoVoidDate = foVoid?.CreatedDate,
            HasVoidRequest = voidRequest != null,
            VoidRequestDocumentNo = docNoToCheck,
            VoidRequestDate = voidRequest?.TxnDateTime,
            IsVoidedInPos = posVoidExists.HasValue,
            IsActiveInPos = posBillActive.HasValue,
            PosBillTotal = posBillTotal,
            PosBillToRoomAmount = billToRoomAmount,
            PosOtherPayments = otherPayments,
        };
    }

    private class PosRow
    {
        public string OrderNo { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }
}
