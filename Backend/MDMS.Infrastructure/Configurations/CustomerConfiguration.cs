using MDMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MDMS.Infrastructure.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.FullName)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(c => c.CustomerNumber)
            .IsRequired()
            .HasMaxLength(20);

        builder.Property(c => c.PhoneNumber)
            .HasMaxLength(20);

        builder.Property(c => c.Email)
            .HasMaxLength(150);

        builder.Property(c => c.Address)
            .HasMaxLength(300);

        builder.HasIndex(c => c.CustomerNumber)
            .IsUnique();

        builder.HasIndex(c => c.ZoneId);

        builder.HasOne(c => c.Zone)
            .WithMany(z => z.Customers)
            .HasForeignKey(c => c.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Meters)
            .WithOne(m => m.Customer)
            .HasForeignKey(m => m.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}