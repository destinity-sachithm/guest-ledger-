using System.Data;
using Dapper;
using GuestLedger.Domain.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GuestLedger.Infrastructure.Repositories;

public class GuestLedgerRepository : IGuestLedgerRepository
{
    private readonly string _connectionString;
    private readonly ILogger<GuestLedgerRepository> _logger;

    public GuestLedgerRepository(IConfiguration configuration, ILogger<GuestLedgerRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("HotelResWeb")
            ?? throw new InvalidOperationException("Connection string 'HotelResWeb' not found.");
        _logger = logger;
    }

    public async Task<bool> HasDataForDateAsync(int propertyId, DateOnly date)
    {
        const string sql = @"
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM DayEndSummaryGuestLedger_AiAgents WITH(NOLOCK)
                WHERE PropertyId = @PropertyId
                  AND CONVERT(DATE, BusinessDate) = @BusinessDate
                  AND IsActive = 1
            ) THEN 1 ELSE 0 END";

        using IDbConnection db = new SqlConnection(_connectionString);
        return await db.ExecuteScalarAsync<bool>(sql, new
        {
            PropertyId = propertyId,
            BusinessDate = date.ToDateTime(TimeOnly.MinValue)
        });
    }

    public async Task RunGuestLedgerAsync(int propertyId, DateOnly date, int userId, Guid runId)
    {
        _logger.LogInformation("Calling SP for PropertyId={PropertyId}, Date={Date}, RunId={RunId}",
            propertyId, date, runId);

        using IDbConnection db = new SqlConnection(_connectionString);
        await db.ExecuteAsync(
            "DayEnd_SummaryGuestLedger_M_Save_Ai_Agent",
            new
            {
                HotelDate = date.ToDateTime(TimeOnly.MinValue),
                UserId = userId,
                PropertyId = propertyId,
                RunId = runId
            },
            commandType: CommandType.StoredProcedure,
            commandTimeout: 120);
    }

    public async Task SoftDeleteExistingAsync(int propertyId, DateOnly dateFrom, DateOnly dateTo)
    {
        const string sql = @"
            UPDATE DayEndSummaryGuestLedger_AiAgents
            SET IsActive = 0, DeactivatedAt = GETDATE()
            WHERE PropertyId = @PropertyId
              AND BusinessDate >= @DateFrom
              AND BusinessDate <= @DateTo
              AND IsActive = 1";

        using IDbConnection db = new SqlConnection(_connectionString);
        await db.ExecuteAsync(sql, new
        {
            PropertyId = propertyId,
            DateFrom = dateFrom.ToDateTime(TimeOnly.MinValue),
            DateTo = dateTo.ToDateTime(TimeOnly.MinValue)
        });
    }
}
