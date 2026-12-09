using MDMS.Application.Phase2Contracts;

namespace MDMS.Application.AlertContracts;

public sealed record AlertStatusChange(string Status, string Note);

public interface IAlertManagementService
{
    Task<ServiceResult<bool>> ChangeStatusAsync(CallerContext caller, int alertId, AlertStatusChange change, CancellationToken ct);
}
