namespace GuestLedger.Domain.Interfaces;

public interface IGuestLedgerRepository
{
    Task RunGuestLedgerAsync(int propertyId, DateOnly date, int userId, Guid runId);
    Task SoftDeleteExistingAsync(int propertyId, DateOnly dateFrom, DateOnly dateTo);
    Task<bool> HasDataForDateAsync(int propertyId, DateOnly date);
}
