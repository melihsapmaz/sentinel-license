using Sentinel.Domain.Common;
using Sentinel.Domain.Enums;

namespace Sentinel.Domain.Entities;

public sealed class Device : BaseEntity, ITenantScoped
{
    private Device()
    {
    }

    private Device(
        Guid tenantId,
        string name,
        string hardwareFingerprint,
        string apiKeyPrefix,
        string apiKeyHash,
        DateTimeOffset createdAtUtc)
        : base(Guid.CreateVersion7(), createdAtUtc)
    {
        TenantId = tenantId;
        Name = name;
        HardwareFingerprint = hardwareFingerprint;
        ApiKeyPrefix = apiKeyPrefix;
        ApiKeyHash = apiKeyHash;
        Status = DeviceStatus.Offline;
    }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string HardwareFingerprint { get; private set; } = string.Empty;

    public string ApiKeyPrefix { get; private set; } = string.Empty;

    public string ApiKeyHash { get; private set; } = string.Empty;

    public DeviceStatus Status { get; private set; }

    public DateTimeOffset? LastSeenAtUtc { get; private set; }

    public static Result<Device> Create(
        Guid tenantId,
        string name,
        string hardwareFingerprint,
        string apiKeyPrefix,
        string apiKeyHash,
        DateTimeOffset nowUtc)
    {
        if (tenantId == Guid.Empty)
        {
            return Result.Failure<Device>(
                Error.Validation("device.tenant_required", "Device must belong to a valid tenant."));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return Result.Failure<Device>(
                Error.Validation("device.name_required", "Device name is required."));
        }

        if (string.IsNullOrWhiteSpace(hardwareFingerprint))
        {
            return Result.Failure<Device>(
                Error.Validation("device.fingerprint_required", "Hardware fingerprint is required."));
        }

        if (string.IsNullOrWhiteSpace(apiKeyPrefix) || string.IsNullOrWhiteSpace(apiKeyHash))
        {
            return Result.Failure<Device>(
                Error.Validation("device.api_key_required", "API key prefix and SHA-256 hash are required."));
        }

        Device device = new(
            tenantId: tenantId,
            name: name.Trim(),
            hardwareFingerprint: hardwareFingerprint.Trim(),
            apiKeyPrefix: apiKeyPrefix.Trim(),
            apiKeyHash: apiKeyHash.Trim().ToLowerInvariant(),
            createdAtUtc: nowUtc);

        return Result.Success(device);
    }

    public Result RecordHeartbeat(DateTimeOffset nowUtc)
    {
        if (Status == DeviceStatus.Revoked)
        {
            return Result.Failure(Error.Forbidden(
                "device.revoked",
                "Revoked device cannot send heartbeats."));
        }

        Status = DeviceStatus.Online;
        LastSeenAtUtc = nowUtc;
        return Result.Success();
    }

    public void MarkOffline()
    {
        if (Status != DeviceStatus.Revoked)
        {
            Status = DeviceStatus.Offline;
        }
    }

    public void Revoke() => Status = DeviceStatus.Revoked;

    public Result RotateApiKey(string nextApiKeyPrefix, string nextApiKeyHash)
    {
        if (Status == DeviceStatus.Revoked)
        {
            return Result.Failure(Error.Conflict(
                "device.revoked",
                "Cannot rotate API key for a revoked device."));
        }

        if (string.IsNullOrWhiteSpace(nextApiKeyPrefix) || string.IsNullOrWhiteSpace(nextApiKeyHash))
        {
            return Result.Failure(Error.Validation(
                "device.api_key_required",
                "New API key prefix and SHA-256 hash are required."));
        }

        ApiKeyPrefix = nextApiKeyPrefix.Trim();
        ApiKeyHash = nextApiKeyHash.Trim().ToLowerInvariant();
        return Result.Success();
    }
}
