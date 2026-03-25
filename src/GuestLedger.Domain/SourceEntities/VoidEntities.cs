using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("VoidExtraPostingDetails")]
public class VoidExtraPostingDetailEntity
{
    [Key]
    public int Id { get; set; }
    public string? RefDocNo { get; set; }
    public string? DocumentNo { get; set; }
    public int PropertyId { get; set; }
    public DateTime? ChargeDate { get; set; }
    public decimal ChargeAmount { get; set; }
    public DateTime? CreatedDate { get; set; }
}

[Table("ExtraPosting_T_Void_ByDocumentNo_SP_Para")]
public class VoidRequestLogEntity
{
    [Key]
    public int Id { get; set; }
    public string? DocumentNumber { get; set; }
    public int PropertyId { get; set; }
    public DateTime? TxnDateTime { get; set; }
}
