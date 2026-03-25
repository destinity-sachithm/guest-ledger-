using GuestLedger.Domain.Entities;

namespace GuestLedger.Domain.Interfaces;

public interface IPropertyRepository
{
    Task<List<Property>> GetAllPropertiesAsync();
}
