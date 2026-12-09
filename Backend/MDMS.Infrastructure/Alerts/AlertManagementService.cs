using MDMS.Application.AlertContracts;
using MDMS.Application.Phase2Contracts;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.PostgreSql;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Alerts;

public sealed class AlertManagementService(ApplicationDbContext db) : IAlertManagementService
{
    public async Task<ServiceResult<bool>> ChangeStatusAsync(CallerContext caller, int alertId, AlertStatusChange change, CancellationToken ct)
    {
        if (!caller.IsZoneAdmin || caller.ZoneId is null) return ServiceResult<bool>.Forbidden();
        var target = change.Status?.Trim();
        var note = change.Note?.Trim() ?? string.Empty;
        if (target is not ("Acknowledged" or "Resolved")) return ServiceResult<bool>.BadRequest("Status must be Acknowledged or Resolved.");
        if (note.Length > 250) return ServiceResult<bool>.BadRequest("Notes may not exceed 250 characters.");

        var alert = await db.Alerts.AsTracking().SingleOrDefaultAsync(a => a.Id == alertId && a.ZoneId == caller.ZoneId, ct);
        if (alert is null) return ServiceResult<bool>.NotFound();
        if (alert.Status == "Resolved") return ServiceResult<bool>.Conflict("Resolved alerts cannot be changed.");
        if (target == "Acknowledged" && alert.Status == "Acknowledged") return ServiceResult<bool>.NoContent();

        alert.Status = target;
        alert.ChangedByUserId = caller.ProfileId;
        alert.ChangedAtUtc = DateTime.UtcNow;
        alert.Note = note;
        db.AuditLogs.Add(new AuditLog
        {
            UserId = caller.ProfileId, Action = target, Resource = $"Alert/{alert.Id}",
            Status = "Success", Timestamp = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.NoContent();
    }
}
