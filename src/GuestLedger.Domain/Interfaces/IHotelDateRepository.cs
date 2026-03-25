namespace GuestLedger.Domain.Interfaces;

public interface IHotelDateRepository
{
    Task<DateOnly?> GetHotelDateAsync(int propertyId);
}
