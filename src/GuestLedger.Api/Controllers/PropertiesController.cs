using GuestLedger.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GuestLedger.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PropertiesController : ControllerBase
{
    private readonly IPropertyRepository _propertyRepository;
    private readonly IHotelDateRepository _hotelDateRepository;

    public PropertiesController(IPropertyRepository propertyRepository, IHotelDateRepository hotelDateRepository)
    {
        _propertyRepository = propertyRepository;
        _hotelDateRepository = hotelDateRepository;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var properties = await _propertyRepository.GetAllPropertiesAsync();
        return Ok(properties);
    }

    [HttpGet("{propertyId}/hotel-date")]
    public async Task<IActionResult> GetHotelDate(int propertyId)
    {
        var hotelDate = await _hotelDateRepository.GetHotelDateAsync(propertyId);
        if (hotelDate is null)
        {
            return NotFound(new { message = $"Hotel date not found for PropertyId {propertyId}." });
        }

        return Ok(new { propertyId, hotelDate });
    }
}
