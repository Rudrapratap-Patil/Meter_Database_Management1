using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Configurations;

public sealed class MeterConfiguration : IEntityTypeConfiguration<Meter>
{
    public void Configure(EntityTypeBuilder<Meter> builder)
    {
        builder.ToTable("Meters");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.MeterNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(m => m.MeterType)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.Property(m => m.Status)
            .HasConversion<string>()
            .HasMaxLength(30);

        builder.HasIndex(m => m.MeterNumber)
            .IsUnique();

        builder.HasIndex(m => m.CustomerId);

        builder.HasOne(m => m.Customer)
            .WithMany(c => c.Meters)
            .HasForeignKey(m => m.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}