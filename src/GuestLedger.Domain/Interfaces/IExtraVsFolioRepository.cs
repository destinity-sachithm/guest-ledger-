using GuestLedger.Domain.Entities;

namespace GuestLedger.Domain.Interfaces;

public interface IExtraVsFolioRepository
{
    Task<List<ExtraPostingVsFolioComparison>> CompareExtraVsFolioAsync(
        int propertyId, DateOnly businessDate, CancellationToken ct = default);
}
