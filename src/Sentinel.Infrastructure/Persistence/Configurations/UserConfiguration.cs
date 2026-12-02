using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sentinel.Domain.Entities;

namespace Sentinel.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Users");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .IsRequired();

        builder.Property(x => x.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(x => x.PasswordHash)
            .IsRequired()
            .HasMaxLength(512);

        builder.Property(x => x.Role)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(x => x.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(x => x.RefreshTokenHash)
            .HasMaxLength(64);

        builder.Property(x => x.RefreshTokenExpiresAtUtc);

        builder.Property(x => x.PreviousRefreshTokenHash)
            .HasMaxLength(64);

        builder.Property(x => x.RefreshTokenRotatedAtUtc);

        builder.Property(x => x.SessionVersion)
            .IsRequired()
            .HasDefaultValue(1);

        builder.Property(x => x.CreatedAtUtc)
            .IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.TenantId, x.Email })
            .IsUnique()
            .HasDatabaseName("ux_users_tenant_email");

        builder.HasIndex(x => x.RefreshTokenHash)
            .HasFilter("\"RefreshTokenHash\" IS NOT NULL")
            .HasDatabaseName("ix_users_refresh_hash");
    }
}
