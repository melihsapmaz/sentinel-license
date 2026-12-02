using Sentinel.Domain.Common;
using Sentinel.Domain.Enums;

namespace Sentinel.Domain.Entities;

public sealed class Tenant : BaseEntity
{
    private Tenant()
    {
    }

    private Tenant(
        Guid id,
        string name,
        string slug,
        TenantTier tier,
        DateTimeOffset createdAtUtc)
        : base(id, createdAtUtc)
    {
        Name = name;
        Slug = slug;
        Tier = tier;
        Status = TenantStatus.Active;
    }

    public string Name { get; private set; } = string.Empty;

    public string Slug { get; private set; } = string.Empty;

    public TenantTier Tier { get; private set; }

    public TenantStatus Status { get; private set; }

    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    public static Result<Tenant> Create(
        string name,
        string slug,
        TenantTier tier,
        DateTimeOffset nowUtc,
        Guid? explicitId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<Tenant>(
                Error.Validation("tenant.name_required", "Tenant name cannot be empty."));
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            return Result.Failure<Tenant>(
                Error.Validation("tenant.slug_required", "Tenant slug cannot be empty."));
        }

        string normalizedSlug = slug.Trim().ToLowerInvariant();

        Tenant tenant = new(
            id: explicitId ?? Guid.CreateVersion7(),
            name: name.Trim(),
            slug: normalizedSlug,
            tier: tier,
            createdAtUtc: nowUtc);

        return Result.Success(tenant);
    }

    public void Suspend(DateTimeOffset nowUtc)
    {
        Status = TenantStatus.Suspended;
        UpdatedAtUtc = nowUtc;
    }

    public void Activate(DateTimeOffset nowUtc)
    {
        Status = TenantStatus.Active;
        UpdatedAtUtc = nowUtc;
    }
}
