using Dapper;
using GuestLedger.Domain.Entities;
using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public class GlBreakdownRepository : IGlBreakdownRepository
{
    private readonly HotelDbContext _db;
    private readonly ILogger<GlBreakdownRepository> _logger;

    public GlBreakdownRepository(HotelDbContext db, ILogger<GlBreakdownRepository> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<GlBreakdownResponse> GetGlBreakdownAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default)
    {
        _logger.LogInformation("GL breakdown for PropertyId={PropertyId}, Date={Date}", propertyId, businessDate);

        var date = businessDate.ToDateTime(TimeOnly.MinValue);
        var masterIdParam = propertyId.ToString("D5");
        var conn = _db.Database.GetDbConnection();

        // 1. Get GL amounts per category from eFinancials (Current + History)
        var glCategories = await SqlMapper.QueryAsync<(string Category, string Narration, decimal Amount)>(conn,
            @"SELECT Category, Narration, SUM(Amount) AS Amount FROM (
                -- Room Revenue
                SELECT 'Room Revenue' AS Category, 'Room Sale' AS Narration,
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END) AS Amount
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND Narration='Room Sale'
                UNION ALL
                SELECT 'Room Revenue', 'Room Sale (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND Narration='Room Sale'
                UNION ALL
                -- Restaurant
                SELECT 'Restaurant', 'modname=R',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='R'
                UNION ALL
                SELECT 'Restaurant', 'modname=R (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='R'
                UNION ALL
                -- Extra Postings (Bill To Room)
                SELECT 'Extra Postings', 'Bill To Room',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND (narration='Extra Posting Bill Settlement : BILL TO ROOM' OR narration='Extra Posting Bills Settlement of BILL TO ROOM')
                UNION ALL
                SELECT 'Extra Postings', 'Bill To Room (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND (narration='Extra Posting Bill Settlement : BILL TO ROOM' OR narration='Extra Posting Bills Settlement of BILL TO ROOM')
                UNION ALL
                -- Discounts
                SELECT 'Discounts', 'Discount%',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND narration LIKE '%Discount%'
                UNION ALL
                SELECT 'Discounts', 'Discount% (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND narration LIKE '%Discount%'
                UNION ALL
                -- Rebates
                SELECT 'Rebates', 'Rebate%',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND narration LIKE '%Rebate%'
                UNION ALL
                SELECT 'Rebates', 'Rebate% (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND narration LIKE '%Rebate%'
                UNION ALL
                -- Advances
                SELECT 'Advances', 'Advance Received%',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND (narration LIKE 'Advance Received from Document No%' OR narration LIKE 'Transfer of Advance Received from Document No%')
                UNION ALL
                SELECT 'Advances', 'Advance Received% (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND (narration LIKE 'Advance Received from Document No%' OR narration LIKE 'Transfer of Advance Received from Document No%')
                UNION ALL
                -- Settlements
                SELECT 'Settlements', 'Settlement of Room Sales%',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND narration LIKE 'Settlement of Room Sales for Invoice No%'
                UNION ALL
                SELECT 'Settlements', 'Settlement% (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname='H' AND narration LIKE 'Settlement of Room Sales for Invoice No%'
                UNION ALL
                -- Direct Entries
                SELECT 'Direct Entries', 'modname NOT IN (R,H)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..AccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname NOT IN ('R','H')
                UNION ALL
                SELECT 'Direct Entries', 'NOT R,H (History)',
                    SUM(CASE WHEN drcr='D' THEN accamount ELSE accamount*-1 END)
                FROM [eFinancials_Accounting]..accHistoryAccTxnDetails WITH(NOLOCK)
                WHERE MASTERID=@MasterID AND txndate=@TxnDate
                    AND acccode IN (SELECT TOP(1) acccode FROM [eFinancials_Accounting]..Destinity_GLIntegrationAccountMapping WITH(NOLOCK) WHERE blockcode='INH')
                    AND modname NOT IN ('R','H')
            ) X
            GROUP BY Category, Narration
            HAVING SUM(Amount) IS NOT NULL",
            new { MasterID = masterIdParam, TxnDate = date },
            commandTimeout: 60);

        // 2. Get AI Guest Ledger values for same date (aggregated)
        var aiData = await _db.AiGuestLedger
            .Where(a => a.PropertyId == propertyId && a.BusinessDate == date && a.IsActive)
            .GroupBy(a => 1)
            .Select(g => new
            {
                RoomRev = g.Sum(a => a.RoomRev),
                FnB = g.Sum(a => a.FnB),
                ExtraRev = g.Sum(a => a.ExtraRev),
                Discount = g.Sum(a => a.Discount),
                Rebates = g.Sum(a => a.Rebates),
                Deposits = g.Sum(a => a.Deposits),
                Settlements = g.Sum(a => a.Settlements),
            })
            .FirstOrDefaultAsync(ct);

        // 3. Build category comparison
        var glGrouped = glCategories
            .GroupBy(g => g.Category)
            .ToDictionary(g => g.Key, g => (Amount: g.Sum(x => x.Amount), Narration: g.First().Narration));

        var categories = new List<GlCategoryComparison>
        {
            new() { Category = "Room Revenue", GlNarration = "Room Sale", GlAmount = glGrouped.GetValueOrDefault("Room Revenue", (0, "")).Amount, AiAmount = aiData?.RoomRev ?? 0 },
            new() { Category = "Restaurant & F&B", GlNarration = "modname=R", GlAmount = glGrouped.GetValueOrDefault("Restaurant", (0, "")).Amount, AiAmount = aiData?.FnB ?? 0 },
            new() { Category = "Extra Postings", GlNarration = "Bill To Room", GlAmount = glGrouped.GetValueOrDefault("Extra Postings", (0, "")).Amount, AiAmount = aiData?.ExtraRev ?? 0 },
            new() { Category = "Discounts", GlNarration = "Discount%", GlAmount = glGrouped.GetValueOrDefault("Discounts", (0, "")).Amount, AiAmount = aiData?.Discount ?? 0 },
            new() { Category = "Rebates", GlNarration = "Rebate%", GlAmount = glGrouped.GetValueOrDefault("Rebates", (0, "")).Amount, AiAmount = aiData?.Rebates ?? 0 },
            new() { Category = "Advances", GlNarration = "Advance Received%", GlAmount = glGrouped.GetValueOrDefault("Advances", (0, "")).Amount, AiAmount = aiData?.Deposits ?? 0 },
            new() { Category = "Settlements", GlNarration = "Settlement%", GlAmount = glGrouped.GetValueOrDefault("Settlements", (0, "")).Amount, AiAmount = -(aiData?.Settlements ?? 0) },
            new() { Category = "Direct Entries", GlNarration = "NOT R,H", GlAmount = glGrouped.GetValueOrDefault("Direct Entries", (0, "")).Amount, AiAmount = 0 },
        };

        return new GlBreakdownResponse
        {
            PropertyId = propertyId,
            Date = businessDate.ToString("yyyy-MM-dd"),
            Categories = categories
        };
    }
}
