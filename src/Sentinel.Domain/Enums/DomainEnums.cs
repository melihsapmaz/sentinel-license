namespace Sentinel.Domain.Enums;

public enum TenantTier
{
    Standard = 1,
    Enterprise = 2,
    System = 3
}

public enum TenantStatus
{
    Active = 1,
    Suspended = 2
}

public enum UserRole
{
    Operator = 1,
    TenantAdmin = 2,
    SystemAdmin = 3
}

public enum UserStatus
{
    Active = 1,
    Disabled = 2
}

public enum LicenseStatus
{
    Active = 1,
    Suspended = 2,
    Expired = 3,
    Revoked = 4
}

public enum DeviceStatus
{
    Offline = 1,
    Online = 2,
    Revoked = 3
}

public enum SessionStatus
{
    Active = 1,
    Released = 2,
    Expired = 3,
    ForceRevoked = 4
}

public enum TelemetryEventType
{
    HeartbeatMetrics = 1,
    ThermalAlert = 2,
    CrashDump = 3,
    Custom = 4
}
