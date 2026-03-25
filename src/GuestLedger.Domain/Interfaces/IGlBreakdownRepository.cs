using GuestLedger.Domain.Entities;

namespace GuestLedger.Domain.Interfaces;

public interface IGlBreakdownRepository
{
    Task<GlBreakdownResponse> GetGlBreakdownAsync(int propertyId, DateOnly businessDate, CancellationToken ct = default);
}
