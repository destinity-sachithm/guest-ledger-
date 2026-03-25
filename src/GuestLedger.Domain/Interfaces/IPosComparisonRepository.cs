using GuestLedger.Domain.Entities;

namespace GuestLedger.Domain.Interfaces;

public interface IPosComparisonRepository
{
    Task<List<PosToRoomComparison>> ComparePosToRoomAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default);

    Task<PosOrderInvestigation> InvestigateOrderAsync(
        int propertyId, string orderNo, DateOnly businessDate, CancellationToken ct = default);
}
