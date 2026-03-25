using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("ExtraPostingDetails")]
public class ExtraPostingDetailEntity
{
    [Key]
    public int Id { get; set; }
    public int ReservationHeaderId { get; set; }
    public int RoomId { get; set; }
    public int ChargeCodeId { get; set; }
    public DateTime ChargeDate { get; set; }
    public string DocumentNo { get; set; } = string.Empty;
    public string? DocumentNoPrefix { get; set; }
    public string RefDocNo { get; set; } = string.Empty;
    public decimal ChargeAmount { get; set; }       // WITH tax (total)
    public decimal OrginalAmount { get; set; }      // WITHOUT tax (net) — note: column name has typo in DB
    public string DRCR { get; set; } = string.Empty;
    public bool IsBillToRoom { get; set; }
    public bool IsRebate { get; set; }
    public bool? IsRefund { get; set; }
    public bool? IsAdvance { get; set; }
    public int PropertyId { get; set; }
    public int? OriginalReservationHeaderId { get; set; }
    public int? OriginalRoomId { get; set; }
}

[Table("ExtraPostingDetailWiseTaxes")]
public class ExtraPostingDetailWiseTaxEntity
{
    [Key]
    public int Id { get; set; }
    public int ExtraPostingDetailId { get; set; }
    public int? TaxId { get; set; }
    public decimal? Amount { get; set; }
    public string? TaxName { get; set; }
}

[Table("DayEnd_Gl_ExtraPostingDetails")]
public class DayEndGlExtraPostingDetailEntity
{
    [Key]
    public long Id { get; set; }
    public long ReservationHeaderId { get; set; }
    public long ChargeCodeId { get; set; }
    public DateTime ChargeDate { get; set; }
    public decimal ChargeAmount { get; set; }
    public string DRCR { get; set; } = string.Empty;
    public bool IsBillToRoom { get; set; }
    public bool IsRebate { get; set; }
    public long PropertyId { get; set; }
}

[Table("FolioWisePostingBreakUp")]
public class FolioWisePostingBreakUpEntity
{
    [Key]
    public long Id { get; set; }
    public int ReservationHeaderId { get; set; }
    public int? FolioNo { get; set; }
    public DateTime Date { get; set; }
    public int? ChargeCodeId { get; set; }
    public decimal? Amount { get; set; }
    public int PropertyId { get; set; }
    public int? RoomCategoryId { get; set; }
}

[Table("FolioWisePostingBreakUpWiseTax")]
public class FolioWisePostingBreakUpWiseTaxEntity
{
    [Key]
    public long Id { get; set; }
    public int ReservationHeaderId { get; set; }
    public int? ChargeCodeId { get; set; }
    public DateTime ChargeDate { get; set; }
    public decimal? Amount { get; set; }
    public int PropertyId { get; set; }
    public int? TaxTypeId { get; set; }
}

[Table("BillSettlementDetails")]
public class BillSettlementDetailEntity
{
    [Key]
    public int Id { get; set; }
    public int ReservationHeaderID { get; set; }
    public decimal? PaidAmount { get; set; }
    public decimal? ConRateGainOrLoss { get; set; }
    public DateTime ChargeDate { get; set; }
    public int PropertyID { get; set; }
}

[Table("Folio_TransferLog")]
public class FolioTransferLogEntity
{
    [Key]
    public int Id { get; set; }
    public int? ReservationHeaderId { get; set; }
    public int? TransferToReservationHeaderId { get; set; }
    public decimal? TransferTotal { get; set; }
    public DateTime? HotelDate { get; set; }
    public int? PropertyId { get; set; }
    public int? TransferFromRoomId { get; set; }
    public int? TransferToRoomId { get; set; }
}

[Table("DayEndSummaryGuestLedger")]
public class DayEndSummaryGuestLedgerEntity
{
    [Key]
    public long Id { get; set; }
    public DateTime BusinessDate { get; set; }
    public int RoomID { get; set; }
    public string? RoomNo { get; set; }
    public long ReservationHeaderID { get; set; }
    public string? ReservationNo { get; set; }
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
    public long PropertyId { get; set; }
}
