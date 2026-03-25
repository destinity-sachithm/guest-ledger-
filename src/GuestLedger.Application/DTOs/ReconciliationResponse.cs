using GuestLedger.Domain.Entities;

namespace GuestLedger.Application.DTOs;

public class ReconciliationResponse
{
    public int PropertyId { get; set; }
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
    public DateOnly HotelDate { get; set; }
    public Guid RunId { get; set; }
    public int TotalDays { get; set; }
    public int DaysWithDifferences { get; set; }
    public List<DailyComparison> DailyComparisons { get; set; } = new();
    public List<RevenueMismatch> RevenueMismatches { get; set; } = new();
    public List<BalanceMismatch> BalanceMismatches { get; set; } = new();
}
