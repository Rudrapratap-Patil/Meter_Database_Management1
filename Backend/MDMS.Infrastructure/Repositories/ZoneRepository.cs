using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MDMS.Infrastructure.Repositories;

public sealed class ZoneRepository : IZoneRepository
{
    private readonly ApplicationDbContext _context;

    public ZoneRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ZoneDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.Zones
            .AsNoTracking()
            .Select(z => new ZoneDto
            {
                Id = z.Id,
                Name = z.Name,
                Code = z.Code,
                Description = z.Description,
                IsActive = z.IsActive,
                CustomerCount = z.Customers.Count
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ZoneDto?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Zones
            .AsNoTracking()
            .Where(z => z.Id == id)
            .Select(z => new ZoneDto
            {
                Id = z.Id,
                Name = z.Name,
                Code = z.Code,
                Description = z.Description,
                IsActive = z.IsActive,
                CustomerCount = z.Customers.Count
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
