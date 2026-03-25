namespace GuestLedger.Domain.Entities;

/// <summary>
/// Maps to #TotalRev from DayEndSummary_InhouseRevenueMissMatch SP.
/// GlRevenue = eFinancials GL value, FoRevenu = AI Guest Ledger value
/// </summary>
public class RevenueMismatch
{
    public string RevType { get; set; } = string.Empty;
    public decimal GlRevenue { get; set; }
    public decimal FoRevenu { get; set; }
    public decimal DiffTotal { get; set; }
}
