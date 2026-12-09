using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using MDMS.Application.BillingContracts;
using MDMS.Application.Phase2Contracts;
using MDMS.Domain.Entities;
using MDMS.Infrastructure.Phase2Operations;
using MDMS.Infrastructure.PostgreSql;
using MDMS.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Billing;

public sealed class BillingService(ApplicationDbContext db) : IBillingService
{
    public async Task<ServiceResult<PaymentQuote>> GetQuoteAsync(CallerContext caller, int billId, CancellationToken ct)
    {
        if (!caller.IsCustomer) return ServiceResult<PaymentQuote>.Forbidden();
        var bill = await db.Bills.AsNoTracking().SingleOrDefaultAsync(b => b.Id == billId && b.CustomerId == caller.ProfileId, ct);
        if (bill is null) return ServiceResult<PaymentQuote>.NotFound();
        var dueToday = DateOnly.FromDateTime(DateTime.UtcNow);
        var lateFee = dueToday > bill.DueDate && bill.Status != "Paid" ? ElectricityTariff.Official.LateFee : bill.LateFee;
        var baseAmount = bill.EnergyCharge + bill.FixedCharge + bill.ElectricityTax;
        if (baseAmount == 0 && bill.Amount > 0) baseAmount = bill.Amount - bill.LateFee;
        return ServiceResult<PaymentQuote>.Ok(new(bill.Id, decimal.Round(baseAmount + lateFee, 2), lateFee, bill.DueDate, bill.Status));
    }

    public async Task<ServiceResult<BillGenerationResult>> GenerateAsync(CallerContext caller, int year, int month, CancellationToken ct)
    {
        if (!caller.IsEnterprise) return ServiceResult<BillGenerationResult>.Forbidden();
        if (year is < 2000 or > 9998 || month is < 1 or > 12)
            return ServiceResult<BillGenerationResult>.BadRequest("A valid billing year and month are required.");

        var period = new DateOnly(year, month, 1);
        var start = period.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var end = period.AddMonths(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var meters = await db.Meters.AsNoTracking().Where(m => m.IsActive && m.Owner.IsActive && m.Owner.Role == MdmsRoles.Customer)
            .Select(m => new { m.Id, m.Number, m.OwnerId, m.Owner.Name, m.LastReading })
            .ToListAsync(ct);

        int createdCount = 0, existingCount = 0, skipped = 0;
        var messages = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        foreach (var meter in meters)
        {
            if (await db.Bills.AnyAsync(b => b.MeterId == meter.Id && b.Month == period, ct))
            {
                existingCount++;
                continue;
            }

            var dailyReadings = await db.MeterReadings.AsNoTracking()
                .Where(r => r.MeterId == meter.Id && r.Timestamp >= start && r.Timestamp < end && r.Interval == "Daily")
                .OrderBy(r => r.Timestamp).Select(r => new { r.Timestamp, r.Reading, r.Consumption }).ToListAsync(ct);
            if (dailyReadings.Count == 0)
                dailyReadings = await db.MeterReadings.AsNoTracking()
                    .Where(r => r.MeterId == meter.Id && r.Timestamp >= start && r.Timestamp < end && r.Interval == "Hourly")
                    .GroupBy(r => r.Timestamp.Date)
                    .OrderBy(g => g.Key)
                    .Select(g => new { Timestamp = g.Key, Reading = g.OrderByDescending(r => r.Timestamp).Select(r => r.Reading).First(), Consumption = g.Sum(r => r.Consumption) })
                    .ToListAsync(ct);

            var dayUnits = dailyReadings.GroupBy(r => DateOnly.FromDateTime(r.Timestamp))
                .Select(g => new { Date = g.Key, Reading = g.OrderByDescending(r => r.Timestamp).First().Reading, Units = g.Sum(r => r.Consumption) })
                .OrderBy(x => x.Date).ToList();
            decimal units = dayUnits.Sum(x => x.Units);
            var calculation = ElectricityBillCalculator.CalculateBill(units, ElectricityTariff.Official);
            var bill = new Bill
            {
                CustomerId = meter.OwnerId,
                MeterId = meter.Id,
                Month = period,
                EnergyCharge = decimal.Round(calculation.EnergyCharge, 4),
                FixedCharge = calculation.FixedCharge,
                ElectricityTax = decimal.Round(calculation.ElectricityTax, 4),
                LateFee = 0,
                Amount = calculation.Total,
                DueDate = period.AddMonths(1).AddDays(11),
                Status = "Pending",
                GeneratedAtUtc = DateTime.UtcNow
            };
            var total = dayUnits.Count;
            if (total == 0)
                bill.Days.Add(new BillDay { Date = period, Reading = meter.LastReading, Consumption = 0, Cost = bill.Amount });
            else
            {
                decimal allocated = 0;
                for (var index = 0; index < dayUnits.Count; index++)
                {
                    var day = dayUnits[index];
                    var cost = index == total - 1
                        ? bill.Amount - allocated
                        : units > 0 ? decimal.Round(bill.Amount * day.Units / units, 2, MidpointRounding.AwayFromZero) : 0;
                    allocated += cost;
                    bill.Days.Add(new BillDay { Date = day.Date, Reading = day.Reading, Consumption = day.Units, Cost = cost });
                }
            }
            db.Bills.Add(bill);
            createdCount++;
        }

        await db.SaveChangesAsync(ct);
        var actor = await db.Profiles.AsNoTracking().Where(p => p.Id == caller.ProfileId).Select(p => p.Name).SingleOrDefaultAsync(ct) ?? "Enterprise Admin";
        db.AuditLogs.Add(new AuditLog { UserId = caller.ProfileId, Action = "GenerateBills", Resource = $"Bills/{period:yyyy-MM}", Status = "Success", Timestamp = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        messages.Add($"Bill generation for {period:yyyy-MM} completed by {actor}.");
        return ServiceResult<BillGenerationResult>.Ok(new(year, month, createdCount, existingCount, skipped, messages));
    }

    public async Task<ServiceResult<PaymentResult>> PayAsync(CallerContext caller, int billId, PaymentRequest request, CancellationToken ct)
    {
        if (!caller.IsCustomer) return ServiceResult<PaymentResult>.Forbidden();
        var method = request.Method?.Trim();
        if (method is not ("UPI" or "Card" or "NetBanking"))
            return ServiceResult<PaymentResult>.BadRequest("Choose UPI, Card or NetBanking.");
        var key = request.IdempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(key) || key.Length > 80)
            return ServiceResult<PaymentResult>.BadRequest("A valid payment attempt key is required.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var bill = await db.Bills.FromSqlInterpolated($"SELECT * FROM \"Bills\" WHERE \"Id\" = {billId} FOR UPDATE")
            .AsTracking().Include(b => b.Customer).SingleOrDefaultAsync(ct);
        if (bill is null) return ServiceResult<PaymentResult>.NotFound();
        if (bill.CustomerId != caller.ProfileId) return ServiceResult<PaymentResult>.Forbidden();
        var priorAttempt = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.BillId == billId && p.IdempotencyKey == key, ct);
        if (priorAttempt is not null)
        {
            await tx.CommitAsync(ct);
            return ServiceResult<PaymentResult>.Ok(new(priorAttempt.Status == "Succeeded", priorAttempt.Id, priorAttempt.Status,
                priorAttempt.Status == "Succeeded" ? "Payment already completed." : "This payment attempt already finished. Start a new attempt to retry.", priorAttempt.TransactionId));
        }
        if (bill.Status == "Paid") return ServiceResult<PaymentResult>.Conflict("This bill has already been paid.");
        if (bill.Status is not ("Pending" or "Overdue")) return ServiceResult<PaymentResult>.Conflict("This bill is not payable in its current state.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lateFee = today > bill.DueDate ? ElectricityTariff.Official.LateFee : 0m;
        var baseAmount = bill.EnergyCharge + bill.FixedCharge + bill.ElectricityTax;
        if (baseAmount == 0 && bill.Amount > 0) baseAmount = bill.Amount - bill.LateFee;
        var amount = decimal.Round(baseAmount + lateFee, 2, MidpointRounding.AwayFromZero);
        if (lateFee > 0)
        {
            bill.LateFee = lateFee;
            bill.Amount = amount;
        }

        // This is the brief's mock gateway. It never collects or stores real card details.
        await Task.Delay(RandomNumberGenerator.GetInt32(650, 1200), ct);
        var succeeded = RandomNumberGenerator.GetInt32(100) < 80;
        var now = DateTime.UtcNow;
        var payment = new Payment
        {
            BillId = bill.Id,
            Amount = amount,
            Method = method,
            Status = succeeded ? "Succeeded" : "Failed",
            TransactionId = $"MDMS-{Guid.NewGuid():N}".ToUpperInvariant(),
            IdempotencyKey = key,
            CreatedAtUtc = now,
            CompletedAtUtc = now
        };
        db.Payments.Add(payment);
        if (succeeded)
        {
            bill.Status = "Paid";
            bill.PaidOn = today;
            await NotificationQueue.AddAsync(db, bill.CustomerId, "PaymentReceived",
                $"Payment of {amount.ToString("0.00", CultureInfo.InvariantCulture)} was recorded for bill {bill.Id}.", ct);
        }
        db.AuditLogs.Add(new AuditLog { UserId = caller.ProfileId, Action = "Payment", Resource = $"Bill/{bill.Id}/Payment/{payment.TransactionId}", Status = succeeded ? "Success" : "Failure", Timestamp = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceResult<PaymentResult>.Ok(new(succeeded, payment.Id, payment.Status,
            succeeded ? "Payment completed." : "Payment failed. You can retry this bill.", payment.TransactionId));
    }

    public async Task<ServiceResult<IReadOnlyList<PaymentDto>>> GetHistoryAsync(CallerContext caller, CancellationToken ct)
    {
        if (!caller.IsCustomer) return ServiceResult<IReadOnlyList<PaymentDto>>.Forbidden();
        var rows = await db.Payments.AsNoTracking().Where(p => p.Bill.CustomerId == caller.ProfileId)
            .OrderByDescending(p => p.CreatedAtUtc).ThenByDescending(p => p.Id)
            .Select(p => new PaymentDto(p.Id, p.BillId, p.Amount, p.Method, p.Status, p.TransactionId, p.CreatedAtUtc, p.CompletedAtUtc))
            .ToListAsync(ct);
        return ServiceResult<IReadOnlyList<PaymentDto>>.Ok(rows);
    }

    public async Task<ServiceResult<FileDownloadDto>> GetReceiptAsync(CallerContext caller, int paymentId, CancellationToken ct)
    {
        if (!caller.IsCustomer) return ServiceResult<FileDownloadDto>.Forbidden();
        var row = await db.Payments.AsNoTracking().Where(p => p.Id == paymentId && p.Bill.CustomerId == caller.ProfileId && p.Status == "Succeeded")
            .Select(p => new PaymentReceiptDto(
                new PaymentDto(p.Id, p.BillId, p.Amount, p.Method, p.Status, p.TransactionId, p.CreatedAtUtc, p.CompletedAtUtc),
                p.Bill.CustomerId, p.Bill.Customer.Name, p.Bill.Month, p.Bill.Amount, p.Bill.LateFee))
            .SingleOrDefaultAsync(ct);
        if (row is null) return ServiceResult<FileDownloadDto>.NotFound("Successful payment receipt not found.");
        var lines = new[]
        {
            $"Receipt: {row.Payment.TransactionId}", $"Customer: {row.CustomerName} (#{row.CustomerId})",
            $"Statement month: {row.BillMonth:yyyy-MM}", $"Bill: #{row.Payment.BillId}",
            $"Paid: {row.Payment.Amount:0.00}", $"Late fee included: {row.LateFee:0.00}",
            $"Method: {row.Payment.Method}", $"Status: {row.Payment.Status}",
            $"Paid at: {row.Payment.CompletedAtUtc:yyyy-MM-dd HH:mm:ss} UTC"
        };
        return ServiceResult<FileDownloadDto>.Ok(new(PdfDocumentBuilder.Create("MDMS Payment Receipt", lines), "application/pdf", $"receipt-{row.Payment.Id}.pdf"));
    }
}
