using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("FolioHeader")]
public class FolioHeaderEntity
{
    [Key]
    [Column("FolioHeaderID")]
    public long FolioHeaderId { get; set; }
    public long ReservationHeaderID { get; set; }
    public int RoomID { get; set; }
    public int FolioNo { get; set; }
    public int PropertyID { get; set; }
}

[Table("FolioDetails")]
public class FolioDetailEntity
{
    [Key]
    [Column("FolioDetailID")]
    public long FolioDetailId { get; set; }
    public long FolioHeaderID { get; set; }
    public string RefDocNo { get; set; } = string.Empty;
    public int RoomID { get; set; }
    public int ChargeCodeID { get; set; }
    public DateTime ChargeDate { get; set; }
    public decimal? ChargeAmount { get; set; }
    public string DRCR { get; set; } = string.Empty;
    public bool? IsDirectRoomPosting { get; set; }
    public bool? IsComplimentory { get; set; }
    public int? OriginalRoomId { get; set; }
    public int? TransferRefFolioDetailID { get; set; }
}

[Table("FolioDetailsHistory")]
public class FolioDetailHistoryEntity
{
    [Key]
    [Column("FolioDetailID")]
    public long FolioDetailId { get; set; }
    public long FolioHeaderID { get; set; }
    public string RefDocNo { get; set; } = string.Empty;
    public int RoomID { get; set; }
    public int ChargeCodeID { get; set; }
    public DateTime ChargeDate { get; set; }
    public decimal? ChargeAmount { get; set; }
    public string DRCR { get; set; } = string.Empty;
    public bool? IsDirectRoomPosting { get; set; }
    public int? OriginalRoomId { get; set; }
}

[Table("FoliowiseTaxDetails")]
public class FoliowiseTaxDetailEntity
{
    [Key]
    public long Id { get; set; }
    [Column("FolioDetailID")]
    public long FolioDetailId { get; set; }
    public int TaxID { get; set; }
    public decimal? Percentage { get; set; }
    public decimal? Amount { get; set; }
    public string? TaxName { get; set; }
    public DateTime? Date { get; set; }
}

[Table("FoliowiseTaxDetailsHistory")]
public class FoliowiseTaxDetailHistoryEntity
{
    [Key]
    public long Id { get; set; }
    [Column("FolioDetailID")]
    public long FolioDetailId { get; set; }
    public int TaxID { get; set; }
    public decimal? Amount { get; set; }
}
