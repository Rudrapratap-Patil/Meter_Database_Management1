using MDMS.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace MDMS.Domain.Entities;

public sealed class Meter
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(50)]
    public string MeterNumber { get; set; } = string.Empty;

    public MeterType MeterType { get; set; }

    public MeterStatus Status { get; set; } = MeterStatus.Active;

    public Guid CustomerId { get; set; }

    public Customer Customer { get; set; } = null!;

    public DateTime InstallationDate { get; set; }

    public DateTime? LastMaintenanceDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}