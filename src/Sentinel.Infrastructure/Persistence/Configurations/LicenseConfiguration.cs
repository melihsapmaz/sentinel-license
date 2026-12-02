using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sentinel.Domain.Entities;

namespace Sentinel.Infrastructure.Persistence.Configurations;

public sealed class LicenseConfiguration : IEntityTypeConfiguration<License>
{
    public void Configure(EntityTypeBuilder<License> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Licenses", table =>
        {
            table.HasCheckConstraint(
                "ck_licenses_seats_bounds",
                "\"MaxConcurrentSeats\" > 0 AND \"ActiveSeatsCount\" >= 0 AND \"ActiveSeatsCount\" <= \"MaxConcurrentSeats\"");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.ProductCode)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.LicenseKey)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.MaxConcurrentSeats)
            .IsRequired();

        builder.Property(x => x.ActiveSeatsCount)
            .IsRequired();

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(x => x.ExpiresAtUtc)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        // Maps uint Version to PostgreSQL hidden system column 'xmin' (optimistic concurrency)
        builder.Property(x => x.Version)
            .IsRowVersion();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.LicenseKey)
            .IsUnique()
            .HasDatabaseName("ux_licenses_key");

        builder.HasIndex(x => new { x.TenantId, x.Status, x.ExpiresAtUtc })
            .HasDatabaseName("ix_licenses_tenant_status");
    }
}
