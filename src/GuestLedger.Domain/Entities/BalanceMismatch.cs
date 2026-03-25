namespace GuestLedger.Domain.Entities;

public class BalanceMismatch
{
    public int ReservationHeaderID { get; set; }
    public string ReservationNo { get; set; } = string.Empty;
    public DateTime PrevDate { get; set; }
    public decimal PrevClosing { get; set; }
    public DateTime CurrDate { get; set; }
    public decimal CurrOpening { get; set; }
    public decimal Difference { get; set; }
}
