using MDMS.Application.Phase2Contracts;

namespace MDMS.Application.BillingContracts;

public sealed record BillGenerationResult(int Month, int Year, int Created, int Existing, int Skipped, IReadOnlyList<string> Messages);
public sealed record PaymentRequest(string Method, string IdempotencyKey);
public sealed record PaymentQuote(int BillId, decimal Amount, decimal LateFee, DateOnly DueDate, string Status);
public sealed record PaymentResult(bool Succeeded, int? PaymentId, string Status, string Message, string? TransactionId);
public sealed record PaymentDto(int Id, int BillId, decimal Amount, string Method, string Status, string TransactionId, DateTime CreatedAtUtc, DateTime? CompletedAtUtc);
public sealed record PaymentReceiptDto(PaymentDto Payment, int CustomerId, string CustomerName, DateOnly BillMonth, decimal BillAmount, decimal LateFee);
public sealed record MeterReadingInput(int MeterId, DateTime TimestampUtc, decimal RegisterKwh, decimal ConsumptionKwh, string Source);
public sealed record ReadingAcceptedDto(int ReadingId, int MeterId, DateTime TimestampUtc, decimal RegisterKwh, decimal ConsumptionKwh);

public interface IBillingService
{
    Task<ServiceResult<BillGenerationResult>> GenerateAsync(CallerContext caller, int year, int month, CancellationToken ct);
    Task<ServiceResult<PaymentQuote>> GetQuoteAsync(CallerContext caller, int billId, CancellationToken ct);
    Task<ServiceResult<PaymentResult>> PayAsync(CallerContext caller, int billId, PaymentRequest request, CancellationToken ct);
    Task<ServiceResult<IReadOnlyList<PaymentDto>>> GetHistoryAsync(CallerContext caller, CancellationToken ct);
    Task<ServiceResult<FileDownloadDto>> GetReceiptAsync(CallerContext caller, int paymentId, CancellationToken ct);
}

public interface IMeterReadingIngestionService
{
    Task<ServiceResult<ReadingAcceptedDto>> RecordAsync(CallerContext caller, MeterReadingInput reading, CancellationToken ct);
    Task ProcessAsync(MeterReadingInput reading, CancellationToken ct);
}

public interface IReadingUpdatePublisher
{
    Task PublishAsync(int meterId, string meterNumber, int customerId, int zoneId, DateTime timestampUtc,
        decimal registerKwh, decimal consumptionKwh, CancellationToken ct);
}
