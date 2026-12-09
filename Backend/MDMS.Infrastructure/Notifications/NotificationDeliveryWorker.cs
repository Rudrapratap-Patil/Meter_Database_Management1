using MDMS.Application.Phase2Contracts;
using MDMS.Infrastructure.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Notifications;

public sealed class NotificationDeliveryWorker(
    IServiceScopeFactory scopes,
    ILogger<NotificationDeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await DeliverBatchAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Notification delivery batch failed."); }
            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task DeliverBatchAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var email = scope.ServiceProvider.GetRequiredService<IEmailDeliveryService>();
        var cutoff = DateTime.UtcNow.AddMinutes(-2);
        var messages = await db.NotificationMessages.AsTracking().Include(m => m.Recipient)
            .Where(m => !m.Sent && (m.LastAttemptAtUtc == null || m.LastAttemptAtUtc < cutoff))
            .OrderBy(m => m.CreatedAtUtc).Take(20).ToListAsync(ct);
        foreach (var message in messages)
        {
            bool sent;
            if (message.Channel == "Sms")
            {
                logger.LogInformation("Simulated SMS for profile {ProfileId}: {Message}", message.RecipientId, message.Content);
                sent = true;
            }
            else if (message.Channel == "Email" && !string.IsNullOrWhiteSpace(message.Recipient.Email))
                sent = await email.SendAsync(message.Recipient.Email, "MDMS account update", $"<p>{System.Net.WebUtility.HtmlEncode(message.Content)}</p>", ct);
            else sent = false;

            message.Attempts++;
            message.LastAttemptAtUtc = DateTime.UtcNow;
            message.Sent = sent;
        }
        if (messages.Count > 0) await db.SaveChangesAsync(ct);
    }
}
