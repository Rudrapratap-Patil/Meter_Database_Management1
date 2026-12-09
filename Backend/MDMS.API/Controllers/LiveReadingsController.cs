using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using MDMS.Application.BillingContracts;
using MDMS.Application.Phase2Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

public sealed record LiveReadingRequest([Range(1, int.MaxValue)] int MeterId, DateTime TimestampUtc,
    [Range(typeof(decimal), "0", "999999999999")] decimal RegisterKwh, [StringLength(250)] string Source = "Simulator");

[ApiController]
[Route("api/readings")]
[Authorize(Roles = MdmsRoles.EnterpriseAdmin + "," + MdmsRoles.ZoneAdmin)]
public sealed class LiveReadingsController(IMeterReadingIngestionService ingestion) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ingest([FromBody] LiveReadingRequest request, CancellationToken ct)
    {
        int.TryParse(User.FindFirst("profile_id")?.Value, out var profileId);
        int? zoneId = int.TryParse(User.FindFirst("zone_id")?.Value, out var zone) ? zone : null;
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
        var result = await ingestion.RecordAsync(new(profileId, role, zoneId),
            new(request.MeterId, request.TimestampUtc, request.RegisterKwh, 0, request.Source), ct);
        if (result.Succeeded) return StatusCode(result.StatusCode, result.Value);
        return Problem(statusCode: result.StatusCode, title: result.ErrorMessage);
    }
}
