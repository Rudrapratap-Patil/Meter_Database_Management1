using MDMS.Application.BillingContracts;
using MDMS.Application.Phase2Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class BillingWorkflowController(IBillingService billing) : ControllerBase
{
    [HttpPost("billing/generate")]
    [Authorize(Roles = MdmsRoles.EnterpriseAdmin)]
    public async Task<IActionResult> Generate([FromQuery] int year, [FromQuery] int month, CancellationToken ct) =>
        ToActionResult(await billing.GenerateAsync(Caller(), year, month, ct));

    [HttpPost("me/bills/{billId:int}/payments")]
    [Authorize(Roles = MdmsRoles.Customer)]
    public async Task<IActionResult> Pay(int billId, [FromBody] PaymentRequest request, CancellationToken ct) =>
        ToActionResult(await billing.PayAsync(Caller(), billId, request, ct));

    [HttpGet("me/bills/{billId:int}/payment-quote")]
    [Authorize(Roles = MdmsRoles.Customer)]
    public async Task<IActionResult> Quote(int billId, CancellationToken ct) =>
        ToActionResult(await billing.GetQuoteAsync(Caller(), billId, ct));

    [HttpGet("me/payments")]
    [Authorize(Roles = MdmsRoles.Customer)]
    public async Task<IActionResult> History(CancellationToken ct) => ToActionResult(await billing.GetHistoryAsync(Caller(), ct));

    [HttpGet("me/payments/{paymentId:int}/receipt")]
    [Authorize(Roles = MdmsRoles.Customer)]
    public async Task<IActionResult> Receipt(int paymentId, CancellationToken ct) =>
        ToFileResult(await billing.GetReceiptAsync(Caller(), paymentId, ct));

    private CallerContext Caller()
    {
        int.TryParse(User.FindFirst("profile_id")?.Value, out var profileId);
        int? zoneId = int.TryParse(User.FindFirst("zone_id")?.Value, out var zone) ? zone : null;
        return new(profileId, User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? string.Empty, zoneId);
    }

    private IActionResult ToActionResult<T>(ServiceResult<T> result)
    {
        if (result.Succeeded)
            return result.StatusCode == 204 ? NoContent() : StatusCode(result.StatusCode, result.Value);
        return Problem(statusCode: result.StatusCode, title: result.ErrorMessage,
            extensions: result.Errors is null ? null : new Dictionary<string, object?> { ["errors"] = result.Errors });
    }

    private IActionResult ToFileResult(ServiceResult<MDMS.Application.Phase2Contracts.FileDownloadDto> result)
    {
        if (!result.Succeeded || result.Value is null)
            return Problem(statusCode: result.StatusCode, title: result.ErrorMessage);
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }
}
