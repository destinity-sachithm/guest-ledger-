namespace GuestLedger.Domain.Entities;

/// <summary>
/// Maps to #TempAll from DayEndSummary_InhouseRevenueMissMatch SP.
/// Compares GL (eFinancials) vs AI Guest Ledger table.
/// </summary>
public class DailyComparison
{
    public DateTime BusinessDate { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal ClosingBalance { get; set; }

    // GL values (eFinancials)
    public decimal Gl_Room_Rev { get; set; }
    public decimal Gl_ExtraANDRest { get; set; }
    public decimal GL_Discount { get; set; }
    public decimal GL_Rebates { get; set; }
    public decimal GL_Advance { get; set; }
    public decimal Gl_Refund { get; set; }
    public decimal Gl_Settlements { get; set; }
    public decimal DirectEntries { get; set; }
    public decimal TaxRemoval { get; set; }

    // AI Guest Ledger values
    public decimal RoomRev { get; set; }
    public decimal RestAndExtra { get; set; }
    public decimal Discount { get; set; }
    public decimal Rebates { get; set; }
    public decimal Advance { get; set; }
    public decimal Refund { get; set; }
    public decimal Settlements { get; set; }

    // Differences (GL - AI)
    public decimal Diff_RoomRev { get; set; }
    public decimal Diff_RestAndExtra { get; set; }
    public decimal Diff_Discount { get; set; }
    public decimal Diff_Rebates { get; set; }
    public decimal Diff_Advance { get; set; }
    public decimal Diff_Refund { get; set; }
    public decimal Diff_Settlements { get; set; }

    public bool HasDifferences =>
        Math.Abs(Diff_RoomRev) > 0.5m ||
        Math.Abs(Diff_RestAndExtra) > 0.5m ||
        Math.Abs(Diff_Discount) > 0.5m ||
        Math.Abs(Diff_Rebates) > 0.5m ||
        Math.Abs(Diff_Advance) > 0.5m ||
        Math.Abs(Diff_Refund) > 0.5m ||
        Math.Abs(Diff_Settlements) > 0.5m ||
        Math.Abs(DirectEntries) > 0.5m ||
        Math.Abs(TaxRemoval) > 0.5m;
}
