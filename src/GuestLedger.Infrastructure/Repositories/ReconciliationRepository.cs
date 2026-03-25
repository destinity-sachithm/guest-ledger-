using System.Data;
using Dapper;
using GuestLedger.Domain.Entities;
using GuestLedger.Domain.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public class ReconciliationRepository : IReconciliationRepository
{
    private readonly string _connectionString;
    private readonly ILogger<ReconciliationRepository> _logger;

    public ReconciliationRepository(IConfiguration configuration, ILogger<ReconciliationRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("HotelResWeb")
            ?? throw new InvalidOperationException("Connection string 'HotelResWeb' not found.");
        _logger = logger;
    }

    public async Task<(List<DailyComparison> DailyComparisons, List<RevenueMismatch> RevenueMismatches, List<BalanceMismatch> BalanceMismatches)>
        GetComparisonAsync(int propertyId, DateOnly dateFrom, DateOnly dateTo)
    {
        _logger.LogInformation("Calling DayEndSummary_InhouseRevenueMissMatch for PropertyId={PropertyId}, {DateFrom} to {DateTo}",
            propertyId, dateFrom, dateTo);

        using IDbConnection db = new SqlConnection(_connectionString);
        using var multi = await db.QueryMultipleAsync(
            "DayEndSummary_InhouseRevenueMissMatch",
            new
            {
                PropertyID = propertyId,
                DateFrom = dateFrom.ToDateTime(TimeOnly.MinValue),
                DateTo = dateTo.ToDateTime(TimeOnly.MinValue)
            },
            commandType: CommandType.StoredProcedure,
            commandTimeout: 120);

        // Result Set 1: Day-by-day (#TempAll)
        var dailyComparisons = (await multi.ReadAsync<DailyComparison>()).ToList();

        // Result Set 2: Revenue totals (#TotalRev)
        var revenueMismatches = (await multi.ReadAsync<RevenueMismatch>()).ToList();

        // No balance mismatches from this SP — return empty
        var balanceMismatches = new List<BalanceMismatch>();

        return (dailyComparisons, revenueMismatches, balanceMismatches);
    }
}
