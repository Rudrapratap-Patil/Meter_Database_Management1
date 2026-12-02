using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Configurations;

public sealed class ZoneConfiguration : IEntityTypeConfiguration<Zone>
{
    public void Configure(EntityTypeBuilder<Zone> builder)
    {
        builder.ToTable("Zones");

        builder.HasKey(z => z.Id);

        builder.Property(z => z.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(z => z.Code)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(z => z.Description)
            .HasMaxLength(300);

        builder.HasIndex(z => z.Code)
            .IsUnique();

        builder.HasMany(z => z.Customers)
            .WithOne(c => c.Zone)
            .HasForeignKey(c => c.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}