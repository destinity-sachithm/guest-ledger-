namespace GuestLedger.Domain.Entities;

/// <summary>
/// Compares POS Bill To Room (Categlog_vrV2.Paytrans) vs FO Extra Posting (ExtraPostingDetails)
/// per order/document number
/// </summary>
public class PosToRoomComparison
{
    public string OrderNo { get; set; } = string.Empty;
    public decimal PosAmount { get; set; }
    public decimal FoAmount { get; set; }
    public decimal Difference => PosAmount - FoAmount;
    public bool HasMismatch => Math.Abs(Difference) > 0.5m;
    public string Status => PosAmount == 0 ? "Missing in POS"
                          : FoAmount == 0 ? "Missing in FO"
                          : HasMismatch ? "Amount Mismatch"
                          : "OK";
}
