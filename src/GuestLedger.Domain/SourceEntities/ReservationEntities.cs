using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("InhouseReservationHeaders")]
public class InhouseReservationHeader
{
    [Key]
    public int Id { get; set; }
    public string ReservationNo { get; set; } = string.Empty;
    public string? GRCNo { get; set; }
    public DateTime Arrival { get; set; }
    public DateTime? Departure { get; set; }
    public int PropertyId { get; set; }
    public int? AgentId { get; set; }
    public bool? IsStopPosting { get; set; }
}

[Table("CheckedOutReservationHeaders")]
public class CheckedOutReservationHeader
{
    [Key]
    public int Id { get; set; }
    public string ReservationNo { get; set; } = string.Empty;
    public string? GRCNo { get; set; }
    public DateTime Arrival { get; set; }
    public DateTime? Departure { get; set; }
    public DateTime? CheckOutTxnDateTime { get; set; }
    public int PropertyId { get; set; }
}

[Table("InHouseReservationDetails")]
public class InHouseReservationDetail
{
    [Key]
    public int Id { get; set; }
    public int ReservationHeaderId { get; set; }
    public int RoomId { get; set; }
    public DateTime ReservationDate { get; set; }
}

[Table("CheckedOutReservationDetails")]
public class CheckedOutReservationDetail
{
    [Key]
    public int Id { get; set; }
    public int ReservationHeaderId { get; set; }
    public int RoomId { get; set; }
    public DateTime ReservationDate { get; set; }
}
