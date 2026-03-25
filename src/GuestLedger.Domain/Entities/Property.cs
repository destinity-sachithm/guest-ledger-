namespace GuestLedger.Domain.Entities;

public class Property
{
    public int PropertyId { get; set; }
    public string PropertyName { get; set; } = string.Empty;
    public string? PropertyCode { get; set; }
}
