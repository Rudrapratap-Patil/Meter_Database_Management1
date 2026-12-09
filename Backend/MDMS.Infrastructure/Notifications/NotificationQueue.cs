using MDMS.Application.Phase2Contracts;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.PostgreSql;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Notifications;

public static class NotificationQueue
{
    public static async Task AddAsync(ApplicationDbContext db, int recipientId, string type, string content, CancellationToken ct)
    {
        var recipient = await db.Profiles.AsNoTracking().Where(u => u.Id == recipientId)
            .Select(u => new { u.Id, u.Role, u.ZoneId }).SingleOrDefaultAsync(ct);
        if (recipient is null) return;
        var preference = await db.UserNotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == recipientId, ct);
        var enterprise = await db.EnterpriseSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1, ct);
        var zone = recipient.ZoneId.HasValue
            ? await db.ZoneSettings.AsNoTracking().SingleOrDefaultAsync(s => s.ZoneId == recipient.ZoneId, ct)
            : null;
        db.UserInboxNotifications.Add(new UserInboxNotification
        {
            RecipientId = recipient.Id, RecipientRole = recipient.Role, Type = type,
            Message = content, Timestamp = DateTime.UtcNow
        });
        if (preference?.EmailEnabled == true && enterprise?.EmailEnabled == true && (zone?.EmailEnabled ?? true))
            db.NotificationMessages.Add(new NotificationMessage { RecipientId = recipientId, Channel = "Email", Content = content, CreatedAtUtc = DateTime.UtcNow });
        if (preference?.SmsEnabled == true && enterprise?.SmsEnabled == true && (zone?.SmsEnabled ?? true))
            db.NotificationMessages.Add(new NotificationMessage { RecipientId = recipientId, Channel = "Sms", Content = content, CreatedAtUtc = DateTime.UtcNow });
    }
}
