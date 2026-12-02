using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sentinel.Domain.Entities;

namespace Sentinel.Infrastructure.Persistence.Configurations;

public sealed class LicenseSessionConfiguration : IEntityTypeConfiguration<LicenseSession>
{
    public void Configure(EntityTypeBuilder<LicenseSession> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("LicenseSessions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.LicenseId)
            .IsRequired();

        builder.Property(x => x.DeviceId)
            .IsRequired();

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(x => x.AcquiredAtUtc)
            .IsRequired();

        builder.Property(x => x.LastHeartbeatAtUtc)
            .IsRequired();

        builder.Property(x => x.LeaseExpiresAtUtc)
            .IsRequired();

        builder.Property(x => x.ReleasedAtUtc);

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<License>()
            .WithMany()
            .HasForeignKey(x => x.LicenseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Partial unique index: at most ONE active session per (TenantId, LicenseId, DeviceId)
        builder.HasIndex(x => new { x.TenantId, x.LicenseId, x.DeviceId })
            .IsUnique()
            .HasFilter("\"Status\" = 'Active'")
            .HasDatabaseName("ux_sessions_active_device_license");

        // Sweeper index: scans only Active sessions ordered by LeaseExpiresAtUtc
        builder.HasIndex(x => new { x.Status, x.LeaseExpiresAtUtc })
            .HasFilter("\"Status\" = 'Active'")
            .HasDatabaseName("ix_sessions_sweeper_active_exp");

        builder.HasIndex(x => new { x.TenantId, x.LicenseId, x.AcquiredAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_sessions_tenant_license_time");
    }
}
