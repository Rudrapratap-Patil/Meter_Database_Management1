using MDMS.Application.DTOs;

namespace MDMS.Application.Interfaces;

public interface IZoneRepository
{
    Task<IReadOnlyList<ZoneDto>> GetAllAsync(
        CancellationToken cancellationToken = default);

    Task<ZoneDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}