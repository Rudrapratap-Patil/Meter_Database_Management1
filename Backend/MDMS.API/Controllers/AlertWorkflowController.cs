using System.Security.Claims;
using MDMS.Application.AlertContracts;
using MDMS.Application.Phase2Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[ApiController]
[Authorize(Roles = MdmsRoles.ZoneAdmin)]
[Route("api/alerts")]
public sealed class AlertWorkflowController(IAlertManagementService alerts) : ControllerBase
{
    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, [FromBody] AlertStatusChange change, CancellationToken ct)
    {
        int.TryParse(User.FindFirst("profile_id")?.Value, out var profileId);
        int? zoneId = int.TryParse(User.FindFirst("zone_id")?.Value, out var zone) ? zone : null;
        var result = await alerts.ChangeStatusAsync(new(profileId, User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty, zoneId), id, change, ct);
        return result.Succeeded ? NoContent() : Problem(statusCode: result.StatusCode, title: result.ErrorMessage);
    }
}
