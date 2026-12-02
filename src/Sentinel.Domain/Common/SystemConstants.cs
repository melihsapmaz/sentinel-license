namespace Sentinel.Domain.Common;

public static class SystemConstants
{
    public static readonly Guid BootstrapSystemTenantId =
        Guid.Parse("00000000-0000-7000-8000-000000000001");

    public const string BootstrapSystemTenantSlug = "system";

    public const string BootstrapSystemTenantName = "Sentinel System Administration";

    public static readonly TimeSpan DefaultLeaseDuration = TimeSpan.FromSeconds(90);
}
