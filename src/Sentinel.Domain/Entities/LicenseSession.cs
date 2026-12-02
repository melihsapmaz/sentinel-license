using Sentinel.Domain.Common;
using Sentinel.Domain.Enums;

namespace Sentinel.Domain.Entities;

public sealed class LicenseSession : BaseEntity, ITenantScoped
{
    private LicenseSession()
    {
    }

    private LicenseSession(
        Guid tenantId,
        Guid licenseId,
        Guid deviceId,
        DateTimeOffset acquiredAtUtc,
        DateTimeOffset leaseExpiresAtUtc)
        : base(Guid.CreateVersion7(), acquiredAtUtc)
    {
        TenantId = tenantId;
        LicenseId = licenseId;
        DeviceId = deviceId;
        Status = SessionStatus.Active;
        AcquiredAtUtc = acquiredAtUtc;
        LastHeartbeatAtUtc = acquiredAtUtc;
        LeaseExpiresAtUtc = leaseExpiresAtUtc;
    }

    public Guid TenantId { get; private set; }

    public Guid LicenseId { get; private set; }

    public Guid DeviceId { get; private set; }

    public SessionStatus Status { get; private set; }

    public DateTimeOffset AcquiredAtUtc { get; private set; }

    public DateTimeOffset LastHeartbeatAtUtc { get; private set; }

    public DateTimeOffset LeaseExpiresAtUtc { get; private set; }

    public DateTimeOffset? ReleasedAtUtc { get; private set; }

    public static Result<LicenseSession> Acquire(
        Guid tenantId,
        Guid licenseId,
        Guid deviceId,
        DateTimeOffset nowUtc,
        TimeSpan? leaseDuration = null)
    {
        if (tenantId == Guid.Empty || licenseId == Guid.Empty || deviceId == Guid.Empty)
        {
            return Result.Failure<LicenseSession>(
                Error.Validation("session.identifiers_required", "TenantId, LicenseId, and DeviceId must be non-empty."));
        }

        TimeSpan effectiveDuration = leaseDuration ?? SystemConstants.DefaultLeaseDuration;
        if (effectiveDuration <= TimeSpan.Zero)
        {
            return Result.Failure<LicenseSession>(
                Error.Validation("session.invalid_lease_duration", "Lease duration must be positive."));
        }

        LicenseSession session = new(
            tenantId: tenantId,
            licenseId: licenseId,
            deviceId: deviceId,
            acquiredAtUtc: nowUtc,
            leaseExpiresAtUtc: nowUtc.Add(effectiveDuration));

        return Result.Success(session);
    }

    public Result ExtendLease(DateTimeOffset nowUtc, TimeSpan? leaseDuration = null)
    {
        if (Status != SessionStatus.Active || LeaseExpiresAtUtc <= nowUtc)
        {
            return Result.Failure(Error.Conflict(
                "session.lease_expired",
                "Session is no longer active or its lease has already expired."));
        }

        TimeSpan effectiveDuration = leaseDuration ?? SystemConstants.DefaultLeaseDuration;
        LastHeartbeatAtUtc = nowUtc;
        LeaseExpiresAtUtc = nowUtc.Add(effectiveDuration);
        return Result.Success();
    }

    public Result Release(DateTimeOffset nowUtc)
    {
        if (Status != SessionStatus.Active)
        {
            return Result.Failure(Error.Conflict(
                "session.not_active",
                $"Session is already in terminal state '{Status}'."));
        }

        Status = SessionStatus.Released;
        ReleasedAtUtc = nowUtc;
        return Result.Success();
    }

    public Result Expire(DateTimeOffset nowUtc)
    {
        if (Status != SessionStatus.Active)
        {
            return Result.Failure(Error.Conflict(
                "session.not_active",
                $"Session is already in terminal state '{Status}'."));
        }

        Status = SessionStatus.Expired;
        ReleasedAtUtc = nowUtc;
        return Result.Success();
    }

    public void ForceRevoke(DateTimeOffset nowUtc)
    {
        if (Status == SessionStatus.Active)
        {
            Status = SessionStatus.ForceRevoked;
            ReleasedAtUtc = nowUtc;
        }
    }
}
