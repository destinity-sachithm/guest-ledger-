using GuestLedger.Domain.Entities;

namespace GuestLedger.Domain.Interfaces;

public interface IRoomRevenueRepository
{
    Task<List<ReservationRoomRevenueComparison>> CompareRoomRevenueAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default);
}
