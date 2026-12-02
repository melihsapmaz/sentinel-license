using Sentinel.Domain.Common;
using Sentinel.Domain.Enums;

namespace Sentinel.Domain.Entities;

public sealed class License : BaseEntity, ITenantScoped
{
    private License()
    {
    }

    private License(
        Guid tenantId,
        string productCode,
        string licenseKey,
        int maxConcurrentSeats,
        DateTimeOffset expiresAtUtc,
        DateTimeOffset createdAtUtc)
        : base(Guid.CreateVersion7(), createdAtUtc)
    {
        TenantId = tenantId;
        ProductCode = productCode;
        LicenseKey = licenseKey;
        MaxConcurrentSeats = maxConcurrentSeats;
        ActiveSeatsCount = 0;
        Status = LicenseStatus.Active;
        ExpiresAtUtc = expiresAtUtc;
    }

    public Guid TenantId { get; private set; }

    public string ProductCode { get; private set; } = string.Empty;

    public string LicenseKey { get; private set; } = string.Empty;

    public int MaxConcurrentSeats { get; private set; }

    public int ActiveSeatsCount { get; private set; }

    public LicenseStatus Status { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    /// <summary>
    /// Mapped to PostgreSQL hidden system column 'xmin' for optimistic concurrency detection.
    /// </summary>
    public uint Version { get; private set; }

    public static Result<License> Create(
        Guid tenantId,
        string productCode,
        string licenseKey,
        int maxConcurrentSeats,
        DateTimeOffset expiresAtUtc,
        DateTimeOffset nowUtc)
    {
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<License>(
                Error.Validation("license.tenant_required", "License must belong to a valid tenant."));
        }

        if (string.IsNullOrWhiteSpace(productCode))
        {
            return Result.Failure<License>(
                Error.Validation("license.product_code_required", "Product code is required."));
        }

        if (string.IsNullOrWhiteSpace(licenseKey))
        {
            return Result.Failure<License>(
                Error.Validation("license.key_required", "License key is required."));
        }

        if (maxConcurrentSeats <= 0)
        {
            return Result.Failure<License>(
                Error.Validation("license.invalid_seat_quota", "MaxConcurrentSeats must be greater than zero."));
        }

        if (expiresAtUtc <= nowUtc)
        {
            return Result.Failure<License>(
                Error.Validation("license.invalid_expiration", "ExpiresAtUtc must be in the future."));
        }

        License license = new(
            tenantId: tenantId,
            productCode: productCode.Trim().ToUpperInvariant(),
            licenseKey: licenseKey.Trim().ToUpperInvariant(),
            maxConcurrentSeats: maxConcurrentSeats,
            expiresAtUtc: expiresAtUtc,
            createdAtUtc: nowUtc);

        return Result.Success(license);
    }

    public bool HasAvailableSeat(DateTimeOffset nowUtc) =>
        Status == LicenseStatus.Active &&
        ExpiresAtUtc > nowUtc &&
        ActiveSeatsCount < MaxConcurrentSeats;

    public Result TryAcquireSeat(DateTimeOffset nowUtc)
    {
        if (Status != LicenseStatus.Active)
        {
            return Result.Failure(Error.Conflict(
                "license.not_active",
                $"License '{LicenseKey}' is currently '{Status}'."));
        }

        if (ExpiresAtUtc <= nowUtc)
        {
            Status = LicenseStatus.Expired;
            return Result.Failure(Error.Conflict(
                "license.expired",
                $"License '{LicenseKey}' expired at {ExpiresAtUtc:O}."));
        }

        if (ActiveSeatsCount >= MaxConcurrentSeats)
        {
            return Result.Failure(Error.Conflict(
                "license.quota_exceeded",
                $"License '{LicenseKey}' has reached its maximum of {MaxConcurrentSeats} concurrent seats."));
        }

        ActiveSeatsCount++;
        return Result.Success();
    }

    public Result TryReleaseSeat()
    {
        if (ActiveSeatsCount <= 0)
        {
            return Result.Failure(Error.Conflict(
                "license.no_active_seats",
                $"License '{LicenseKey}' has zero active seats to release."));
        }

        ActiveSeatsCount--;
        return Result.Success();
    }

    public void Suspend() => Status = LicenseStatus.Suspended;

    public void Activate() => Status = LicenseStatus.Active;

    public void Revoke() => Status = LicenseStatus.Revoked;
}
