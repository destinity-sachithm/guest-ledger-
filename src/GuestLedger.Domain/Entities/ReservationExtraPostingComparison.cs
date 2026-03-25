namespace GuestLedger.Domain.Entities;

/// <summary>
/// Per-reservation extra posting comparison: ExtraPostingDetails (FO) vs DayEnd_Gl_ExtraPostingDetails (GL)
/// </summary>
public class ReservationExtraPostingComparison
{
    public int ReservationHeaderId { get; set; }
    public string ReservationNo { get; set; } = string.Empty;
    public string RoomNo { get; set; } = string.Empty;
    public string GuestName { get; set; } = string.Empty;

    // FO Side (ExtraPostingDetails)
    public decimal FO_FnB { get; set; }
    public decimal FO_ExtraRev { get; set; }
    public decimal FO_Discount { get; set; }
    public decimal FO_Rebates { get; set; }
    public decimal FO_Advance { get; set; }
    public decimal FO_AdvanceRefund { get; set; }
    public decimal FO_Total { get; set; }

    // GL Side (DayEnd_Gl_ExtraPostingDetails)
    public decimal GL_FnB { get; set; }
    public decimal GL_ExtraRev { get; set; }
    public decimal GL_Discount { get; set; }
    public decimal GL_Rebates { get; set; }
    public decimal GL_Advance { get; set; }
    public decimal GL_AdvanceRefund { get; set; }
    public decimal GL_Total { get; set; }

    // Differences
    public decimal Diff_FnB => FO_FnB - GL_FnB;
    public decimal Diff_ExtraRev => FO_ExtraRev - GL_ExtraRev;
    public decimal Diff_Discount => FO_Discount - GL_Discount;
    public decimal Diff_Rebates => FO_Rebates - GL_Rebates;
    public decimal Diff_Advance => FO_Advance - GL_Advance;
    public decimal Diff_AdvanceRefund => FO_AdvanceRefund - GL_AdvanceRefund;
    public decimal Diff_Total => FO_Total - GL_Total;

    public bool HasMismatch =>
        Math.Abs(Diff_FnB) > 0.5m ||
        Math.Abs(Diff_ExtraRev) > 0.5m ||
        Math.Abs(Diff_Discount) > 0.5m ||
        Math.Abs(Diff_Rebates) > 0.5m ||
        Math.Abs(Diff_Advance) > 0.5m ||
        Math.Abs(Diff_AdvanceRefund) > 0.5m;
}
