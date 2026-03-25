using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("InHouseReservationProfiles")]
public class InHouseReservationProfile
{
    [Key]
    public int Id { get; set; }
    public int ReservationHeaderId { get; set; }
    public int GuestProfileId { get; set; }
    public int GuestProfileTypeId { get; set; }
    public int PropertyId { get; set; }
}

[Table("CheckedOutReservationProfiles")]
public class CheckedOutReservationProfile
{
    [Key]
    public int Id { get; set; }
    public int ReservationHeaderId { get; set; }
    public int GuestProfileId { get; set; }
    public int GuestProfileTypeId { get; set; }
    public int PropertyId { get; set; }
}

[Table("GuestProfiles")]
public class GuestProfile
{
    [Key]
    public int Id { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
}

[Table("GuestProfileTypes")]
public class GuestProfileType
{
    [Key]
    public int Id { get; set; }
    public bool IsMainGuest { get; set; }
}
