using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("Properties")]
public class PropertyEntity
{
    [Key]
    public int Id { get; set; }
    public string? Prefix { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

[Table("FOSettings")]
public class FOSettingsEntity
{
    [Key]
    public int PropertyId { get; set; }
    public DateTime CurrentDate { get; set; }
    public int? AccommodationChargeCodeId { get; set; }
}

[Table("ChargeCodes")]
public class ChargeCodeEntity
{
    [Key]
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? RevenueType { get; set; }
}

[Table("RoomDetails")]
public class RoomDetailEntity
{
    [Key]
    public int Id { get; set; }
    public string? RoomCode { get; set; }
    public bool? ConciderForOccupancy { get; set; }
    public int PropertyId { get; set; }
}
