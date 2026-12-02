using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sentinel.Domain.Entities;

namespace Sentinel.Infrastructure.Persistence.Configurations;

public sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Devices");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(x => x.HardwareFingerprint)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(x => x.ApiKeyPrefix)
            .IsRequired()
            .HasMaxLength(16);

        builder.Property(x => x.ApiKeyHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(x => x.LastSeenAtUtc);

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ApiKeyHash)
            .IsUnique()
            .HasDatabaseName("ux_devices_api_key_hash");

        builder.HasIndex(x => new { x.TenantId, x.HardwareFingerprint })
            .IsUnique()
            .HasDatabaseName("ux_devices_tenant_hw");

        builder.HasIndex(x => new { x.TenantId, x.Status, x.LastSeenAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_devices_tenant_status");
    }
}
