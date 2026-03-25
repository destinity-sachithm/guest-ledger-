using GuestLedger.Domain.Entities;

namespace GuestLedger.Domain.Interfaces;

public interface IReconciliationRepository
{
    Task<(List<DailyComparison> DailyComparisons, List<RevenueMismatch> RevenueMismatches, List<BalanceMismatch> BalanceMismatches)>
        GetComparisonAsync(int propertyId, DateOnly dateFrom, DateOnly dateTo);
}
