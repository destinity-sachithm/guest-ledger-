using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GuestLedger.Infrastructure.Repositories;

public class HotelDateRepository : IHotelDateRepository
{
    private readonly HotelDbContext _db;

    public HotelDateRepository(HotelDbContext db) => _db = db;

    public async Task<DateOnly?> GetHotelDateAsync(int propertyId)
    {
        var result = await _db.FOSettings
            .Where(f => f.PropertyId == propertyId)
            .Select(f => f.CurrentDate)
            .FirstOrDefaultAsync();

        return result == default ? null : DateOnly.FromDateTime(result);
    }
}
