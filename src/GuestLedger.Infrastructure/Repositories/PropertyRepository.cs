using GuestLedger.Domain.Entities;
using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GuestLedger.Infrastructure.Repositories;

public class PropertyRepository : IPropertyRepository
{
    private readonly HotelDbContext _db;

    public PropertyRepository(HotelDbContext db) => _db = db;

    public async Task<List<Property>> GetAllPropertiesAsync()
    {
        return await _db.Properties
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .Select(p => new Property
            {
                PropertyId = p.Id,
                PropertyName = p.Name,
                PropertyCode = p.Prefix
            })
            .ToListAsync();
    }
}
