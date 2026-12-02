using MDMS.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ZonesController : ControllerBase
{
    private readonly IZoneRepository _zoneRepository;

    public ZonesController(IZoneRepository zoneRepository)
    {
        _zoneRepository = zoneRepository;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        var zones = await _zoneRepository.GetAllAsync(cancellationToken);
        return Ok(zones);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var zone = await _zoneRepository.GetByIdAsync(id, cancellationToken);

        if (zone is null)
            return NotFound();

        return Ok(zone);
    }
}
