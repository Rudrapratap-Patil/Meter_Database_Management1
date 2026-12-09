using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace MDMS.API.Hubs;

[Authorize]
public sealed class MeterUpdatesHub : Hub
{
    public Task JoinZone(int zoneId)
    {
        var role = Context.User?.FindFirst(ClaimTypes.Role)?.Value;
        var scopedZone = Context.User?.FindFirst("zone_id")?.Value;
        if (role == "EnterpriseAdmin" || role == "ZoneAdmin" && int.TryParse(scopedZone, out var id) && id == zoneId)
            return Groups.AddToGroupAsync(Context.ConnectionId, $"zone:{zoneId}");
        throw new HubException("You cannot subscribe to this zone.");
    }

    public Task JoinMyMeters()
    {
        if (Context.User?.FindFirst(ClaimTypes.Role)?.Value != "Customer" ||
            !int.TryParse(Context.User.FindFirst("profile_id")?.Value, out var id))
            throw new HubException("Customer access is required.");
        return Groups.AddToGroupAsync(Context.ConnectionId, $"customer:{id}");
    }
}
