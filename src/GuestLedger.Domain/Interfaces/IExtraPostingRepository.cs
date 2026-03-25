using GuestLedger.Domain.Entities;

namespace GuestLedger.Domain.Interfaces;

public interface IExtraPostingRepository
{
    Task<List<ReservationExtraPostingComparison>> CompareExtraPostingsAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default);
}
