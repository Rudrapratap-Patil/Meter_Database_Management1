using MDMS.Application.BillingContracts;
using MDMS.Application.Phase2Contracts;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.PostgreSql;
using MDMS.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MDMS.Infrastructure.Readings;

public sealed class MeterReadingIngestionService(
    ApplicationDbContext db,
    IReadingUpdatePublisher publisher,
    ILogger<MeterReadingIngestionService> logger) : IMeterReadingIngestionService
{
    public async Task<ServiceResult<ReadingAcceptedDto>> RecordAsync(CallerContext caller, MeterReadingInput input, CancellationToken ct)
    {
        var meterScope = await db.Meters.AsNoTracking().Where(m => m.Id == input.MeterId)
            .Select(m => new { m.Id, ZoneId = m.Owner.ZoneId, m.IsActive, OwnerActive = m.Owner.IsActive })
            .SingleOrDefaultAsync(ct);
        if (meterScope is null) return ServiceResult<ReadingAcceptedDto>.NotFound("Meter not found.");
        if (caller.IsZoneAdmin && meterScope.ZoneId != caller.ZoneId) return ServiceResult<ReadingAcceptedDto>.Forbidden();
        if (!caller.IsEnterprise && !caller.IsZoneAdmin) return ServiceResult<ReadingAcceptedDto>.Forbidden();
        if (!meterScope.IsActive || !meterScope.OwnerActive) return ServiceResult<ReadingAcceptedDto>.Conflict("Inactive meters cannot receive readings.");
        if (input.TimestampUtc.Kind != DateTimeKind.Utc || input.TimestampUtc > DateTime.UtcNow.AddMinutes(2) ||
            input.RegisterKwh < 0 || string.IsNullOrWhiteSpace(input.Source) || input.Source.Length > 250)
            return ServiceResult<ReadingAcceptedDto>.BadRequest("Timestamp must be UTC and register/source values must be valid.");

        var accepted = await PersistAsync(input, ct);
        return accepted is null ? ServiceResult<ReadingAcceptedDto>.Conflict("A reading already exists for this meter and timestamp.")
            : ServiceResult<ReadingAcceptedDto>.Created(accepted);
    }

    public async Task ProcessAsync(MeterReadingInput input, CancellationToken ct)
    {
        if (input.TimestampUtc.Kind != DateTimeKind.Utc || input.TimestampUtc > DateTime.UtcNow.AddMinutes(2) ||
            input.RegisterKwh < 0 || string.IsNullOrWhiteSpace(input.Source) || input.Source.Length > 250)
            throw new ArgumentException("Invalid meter reading message.", nameof(input));
        await PersistAsync(input, ct);
    }

    private async Task<ReadingAcceptedDto?> PersistAsync(MeterReadingInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var meter = await db.Meters.FromSqlInterpolated($"SELECT * FROM \"Meters\" WHERE \"Id\" = {input.MeterId} FOR UPDATE")
            .AsTracking().Include(m => m.Owner).SingleOrDefaultAsync(ct);
        if (meter is null || !meter.IsActive || !meter.Owner.IsActive) return null;
        if (await db.MeterReadings.AnyAsync(r => r.MeterId == meter.Id && r.Interval == "Hourly" && r.Timestamp == input.TimestampUtc, ct))
            return null;
        var previous = await db.MeterReadings.Where(r => r.MeterId == meter.Id)
            .OrderByDescending(r => r.Timestamp).Select(r => new { r.Timestamp, r.Reading }).FirstOrDefaultAsync(ct);
        var previousRegister = previous?.Reading ?? meter.LastReading;
        if (previous is not null && input.TimestampUtc < previous.Timestamp)
            throw new InvalidOperationException("Meter readings must arrive in timestamp order.");
        if (input.RegisterKwh < previousRegister)
            throw new InvalidOperationException("Meter register cannot move backwards.");
        var consumption = input.RegisterKwh - previousRegister;
        var row = new MeterReading
        {
            MeterId = meter.Id, Timestamp = input.TimestampUtc, Reading = input.RegisterKwh,
            Consumption = consumption, Interval = "Hourly", Source = input.Source.Trim(), Notes = string.Empty
        };
        db.MeterReadings.Add(row);
        meter.LastReading = input.RegisterKwh;
        await EvaluateThresholdsAsync(meter, row, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await publisher.PublishAsync(meter.Id, meter.Number, meter.OwnerId, meter.Owner.ZoneId!.Value, row.Timestamp, row.Reading, row.Consumption, ct);
        return new(row.Id, meter.Id, row.Timestamp, row.Reading, row.Consumption);
    }

    private async Task EvaluateThresholdsAsync(Meter meter, MeterReading reading, CancellationToken ct)
    {
        var settings = await db.ZoneSettings.SingleOrDefaultAsync(s => s.ZoneId == meter.Owner.ZoneId, ct);
        if (settings is null) return;
        var dayStart = DateTime.SpecifyKind(reading.Timestamp.Date, DateTimeKind.Utc);
        var dayEnd = dayStart.AddDays(1);
        bool hasDailySnapshot = await db.MeterReadings.AnyAsync(r => r.MeterId == meter.Id && r.Interval == "Daily" && r.Timestamp >= dayStart && r.Timestamp < dayEnd, ct);
        var existingUnits = hasDailySnapshot
            ? await db.MeterReadings.Where(r => r.MeterId == meter.Id && r.Interval == "Daily" && r.Timestamp >= dayStart && r.Timestamp < dayEnd).SumAsync(r => (decimal?)r.Consumption, ct) ?? 0m
            : await db.MeterReadings.Where(r => r.MeterId == meter.Id && r.Interval == "Hourly" && r.Timestamp >= dayStart && r.Timestamp < dayEnd).SumAsync(r => (decimal?)r.Consumption, ct) ?? 0m;
        var dailyUnits = existingUnits + (hasDailySnapshot ? 0m : reading.Consumption);
        if (dailyUnits >= settings.HighConsumptionKwh)
            await AddAlertAsync(meter, "HighConsumption", "Critical", $"Daily consumption reached {dailyUnits:0.###} kWh, above the configured high threshold.", ct);

        var prior = await db.MeterReadings.AsNoTracking().Where(r => r.MeterId == meter.Id && r.Id != reading.Id)
            .OrderByDescending(r => r.Timestamp).Select(r => (DateTime?)r.Timestamp).FirstOrDefaultAsync(ct);
        if (prior.HasValue && reading.Timestamp - prior.Value > TimeSpan.FromMinutes(settings.AbnormalFrequencyMinutes))
            await AddAlertAsync(meter, "AbnormalFrequency", "Warning", "The configured reading interval elapsed without a meter update.", ct);
    }

    private async Task AddAlertAsync(Meter meter, string rule, string severity, string message, CancellationToken ct)
    {
        bool active = await db.Alerts.AnyAsync(a => a.MeterId == meter.Id && a.Rule == rule && a.Status != "Resolved", ct);
        if (active) return;
        db.Alerts.Add(new Alert
        {
            ZoneId = meter.Owner.ZoneId!.Value, MeterId = meter.Id, Rule = rule, Type = "Consumption",
            Severity = severity, Status = "Open", Message = message, Timestamp = DateTime.UtcNow
        });
        var profile = await db.Profiles.AsNoTracking().Where(u => u.Id == meter.OwnerId)
            .Select(u => new { u.Id, u.Role }).SingleAsync(ct);
        await NotificationQueue.AddAsync(db, profile.Id, "MeterAlert", $"{meter.Number}: {message}", ct);
        if (severity == "Critical")
        {
            var zoneAdmins = await db.Profiles.AsNoTracking().Where(u => u.ZoneId == meter.Owner.ZoneId && u.Role == MdmsRoles.ZoneAdmin && u.IsActive)
                .Select(u => new { u.Id, u.Role }).ToListAsync(ct);
            foreach (var admin in zoneAdmins)
                await NotificationQueue.AddAsync(db, admin.Id, "CriticalAlert", $"{meter.Number}: {message}", ct);
        }
        logger.LogInformation("Created {Rule} alert for meter {MeterId}", rule, meter.Id);
    }
}
