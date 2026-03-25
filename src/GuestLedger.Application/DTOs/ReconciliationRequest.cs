namespace GuestLedger.Application.DTOs;

public class ReconciliationRequest
{
    public int PropertyId { get; set; }
    public DateOnly DateFrom { get; set; }
    public DateOnly DateTo { get; set; }
}
