using System.ComponentModel.DataAnnotations;

namespace MDMS.Web.Models;

public sealed class MeterPreviewForm
{
    [Required, StringLength(40)] public string MeterNumber { get; set; } = "";
    [Required, Range(1, int.MaxValue)] public int OwnerId { get; set; }
    [Required, StringLength(60)] public string TariffCategory { get; set; } = "";
    [Required, DataType(DataType.Date)] public DateOnly? InstalledOn { get; set; }
}

public sealed class CustomerPreviewForm
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, Phone] public string Phone { get; set; } = "";
}

public sealed class ZonePreviewForm
{
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, Range(1, int.MaxValue)] public int AdminId { get; set; }
    [Required, StringLength(100)] public string Location { get; set; } = "";
    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "Enter a 6-digit pincode.")] public string Pincode { get; set; } = "";
    [StringLength(500)] public string? Description { get; set; }
}
