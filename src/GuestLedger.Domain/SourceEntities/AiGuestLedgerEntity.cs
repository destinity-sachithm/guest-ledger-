using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("DayEndSummaryGuestLedger_AiAgents")]
public class AiGuestLedgerEntity
{
    [Key]
    public long Id { get; set; }
    public DateTime BusinessDate { get; set; }
    public int RoomID { get; set; }
    public string RoomNo { get; set; } = string.Empty;
    public long ReservationHeaderID { get; set; }
    public string ReservationNo { get; set; } = string.Empty;
    public string? GRCNo { get; set; }
    public string? GuestName { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal RoomRev { get; set; }
    public decimal FnB { get; set; }
    public decimal ExtraRev { get; set; }
    public decimal Rebates { get; set; }
    public decimal Deposits { get; set; }
    public decimal DepositRefund { get; set; }
    public decimal PostingIn { get; set; }
    public decimal PostingOut { get; set; }
    public decimal Settlements { get; set; }
    public decimal? GainOrLoss { get; set; }
    public decimal ClosingBalance { get; set; }
    public decimal Discount { get; set; }
    public decimal? TaxRemoval { get; set; }
    public int PropertyId { get; set; }
    public DateTime SystemDate { get; set; }
    public int UserId { get; set; }
    public bool IsActive { get; set; }
    public Guid RunId { get; set; }
    public DateTime? DeactivatedAt { get; set; }
    public int ProcessedByUserId { get; set; }
}
