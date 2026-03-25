using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GuestLedger.Domain.SourceEntities;

[Table("RoomCategories")]
public class RoomCategoryEntity
{
    [Key]
    public int Id { get; set; }
    public string? Name { get; set; }
}

[Table("TaxTypes")]
public class TaxTypeEntity
{
    [Key]
    public int Id { get; set; }
    public string? Name { get; set; }
}
