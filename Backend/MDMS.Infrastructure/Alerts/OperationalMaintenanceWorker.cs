using MDMS.Application.Phase2Contracts;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Notifications;
using MDMS.Infrastructure.PostgreSql;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Alerts;

/// <summary>Evaluates time-based meter rules and applies configured data retention.</summary>
public sealed class OperationalMaintenanceWorker(
    IServiceScopeFactory scopes,
    ILogger<OperationalMaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Operational maintenance run failed."); }
            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.UtcNow;
        var yesterday = DateOnly.FromDateTime(now).AddDays(-1);
        var dayStart = yesterday.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);

        var settings = await db.ZoneSettings.AsNoTracking().ToListAsync(ct);
        var meters = await db.Meters.AsNoTracking()
            .Where(m => m.IsActive && m.Owner.IsActive)
            .Select(m => new { m.Id, m.Number, m.OwnerId, ZoneId = m.Owner.ZoneId!.Value })
            .ToListAsync(ct);
        foreach (var meter in meters)
        {
            var zoneSettings = settings.SingleOrDefault(s => s.ZoneId == meter.ZoneId);
            if (zoneSettings is null) continue;

            var latest = await db.MeterReadings.AsNoTracking().Where(r => r.MeterId == meter.Id)
                .MaxAsync(r => (DateTime?)r.Timestamp, ct);
            if (!latest.HasValue || latest.Value < now.AddHours(-zoneSettings.InactiveMeterHours))
                await AddAlertAsync(db, meter.Id, meter.ZoneId, meter.OwnerId, meter.Number,
                    "InactiveMeter", "Warning", $"No meter reading has arrived within {zoneSettings.InactiveMeterHours} hours.", ct);

            bool hasDaily = await db.MeterReadings.AnyAsync(r => r.MeterId == meter.Id && r.Interval == "Daily" && r.Timestamp >= dayStart && r.Timestamp < dayEnd, ct);
            decimal? dailyUse = hasDaily
                ? await db.MeterReadings.Where(r => r.MeterId == meter.Id && r.Interval == "Daily" && r.Timestamp >= dayStart && r.Timestamp < dayEnd).SumAsync(r => (decimal?)r.Consumption, ct)
                : await db.MeterReadings.Where(r => r.MeterId == meter.Id && r.Interval == "Hourly" && r.Timestamp >= dayStart && r.Timestamp < dayEnd).SumAsync(r => (decimal?)r.Consumption, ct);
            if (dailyUse.HasValue && dailyUse.Value < zoneSettings.LowConsumptionKwh)
                await AddAlertAsync(db, meter.Id, meter.ZoneId, meter.OwnerId, meter.Number,
                    "LowConsumption", "Warning", $"Daily consumption was {dailyUse.Value:0.###} kWh, below the configured low threshold.", ct);
        }

        await db.SaveChangesAsync(ct);
        await db.Bills.Where(b => b.Status == "Pending" && b.DueDate < DateOnly.FromDateTime(now))
            .ExecuteUpdateAsync(setters => setters.SetProperty(b => b.Status, "Overdue"), ct);
        var enterprise = await db.EnterpriseSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1, ct);
        if (enterprise is not null)
        {
            var readingCutoff = now.AddMonths(-enterprise.DataRetentionMonths);
            var auditCutoff = now.AddMonths(-enterprise.AuditRetentionMonths);
            await db.MeterReadings.Where(r => r.Timestamp < readingCutoff).ExecuteDeleteAsync(ct);
            await db.AuditLogs.Where(a => a.Timestamp < auditCutoff).ExecuteDeleteAsync(ct);
            await db.NotificationMessages.Where(m => m.Sent && m.CreatedAtUtc < auditCutoff).ExecuteDeleteAsync(ct);
        }
    }

    private static async Task AddAlertAsync(ApplicationDbContext db, int meterId, int zoneId, int customerId,
        string meterNumber, string rule, string severity, string message, CancellationToken ct)
    {
        if (await db.Alerts.AnyAsync(a => a.MeterId == meterId && a.Rule == rule && a.Status != "Resolved", ct)) return;
        db.Alerts.Add(new Alert
        {
            MeterId = meterId, ZoneId = zoneId, Rule = rule, Type = "MeterHealth",
            Severity = severity, Status = "Open", Message = message, Timestamp = DateTime.UtcNow
        });
        await NotificationQueue.AddAsync(db, customerId, "MeterAlert", $"{meterNumber}: {message}", ct);
    }
}
