using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sentinel.Domain.Entities;

namespace Sentinel.Infrastructure.Persistence.Configurations;

public sealed class TelemetryEventConfiguration : IEntityTypeConfiguration<TelemetryEvent>
{
    public void Configure(EntityTypeBuilder<TelemetryEvent> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("TelemetryEvents");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.DeviceId)
            .IsRequired();

        builder.Property(x => x.ClientEventId)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(x => x.EventType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(x => x.PayloadJson)
            .IsRequired()
            .HasColumnName("Payload")
            .HasColumnType("jsonb");

        builder.Property(x => x.RecordedAtUtc)
            .IsRequired();

        builder.Property(x => x.IngestedAtUtc)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.TenantId, x.DeviceId, x.ClientEventId })
            .IsUnique()
            .HasDatabaseName("ux_telemetry_dedup");

        builder.HasIndex(x => new { x.TenantId, x.DeviceId, x.RecordedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_telemetry_tenant_device_time");
    }
}
