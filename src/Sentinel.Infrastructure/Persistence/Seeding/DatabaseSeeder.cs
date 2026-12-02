using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sentinel.Domain.Common;
using Sentinel.Domain.Entities;
using Sentinel.Domain.Enums;

namespace Sentinel.Infrastructure.Persistence.Seeding;

public sealed partial class DatabaseSeeder
{
    private const string DemoTenantSlug = "acme-robotics";
    private const string DemoLicenseKey = "SNTL-DEMO-2026-0001";

    private readonly AppDbContext _dbContext;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(AppDbContext dbContext, ILogger<DatabaseSeeder> logger)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(logger);

        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        bool hasChanges = false;

        bool systemTenantExists = await _dbContext.Tenants
            .AnyAsync(x => x.Id == SystemConstants.BootstrapSystemTenantId, cancellationToken);

        if (!systemTenantExists)
        {
            Tenant systemTenant = Tenant.Create(
                name: SystemConstants.BootstrapSystemTenantName,
                slug: SystemConstants.BootstrapSystemTenantSlug,
                tier: TenantTier.System,
                nowUtc: nowUtc,
                explicitId: SystemConstants.BootstrapSystemTenantId).Value;

            _dbContext.Tenants.Add(systemTenant);
            hasChanges = true;
            LogSystemTenantSeeded(_logger, systemTenant.Id);
        }

        Tenant? demoTenant = await _dbContext.Tenants
            .FirstOrDefaultAsync(x => x.Slug == DemoTenantSlug, cancellationToken);

        if (demoTenant is null)
        {
            demoTenant = Tenant.Create(
                name: "Acme Robotics Industrial",
                slug: DemoTenantSlug,
                tier: TenantTier.Enterprise,
                nowUtc: nowUtc).Value;

            _dbContext.Tenants.Add(demoTenant);
            hasChanges = true;
            LogDemoTenantSeeded(_logger, demoTenant.Slug);
        }

        bool demoLicenseExists = await _dbContext.Licenses
            .AnyAsync(x => x.LicenseKey == DemoLicenseKey, cancellationToken);

        if (!demoLicenseExists)
        {
            License demoLicense = License.Create(
                tenantId: demoTenant.Id,
                productCode: "SENTINEL-EDGE-PRO",
                licenseKey: DemoLicenseKey,
                maxConcurrentSeats: 5,
                expiresAtUtc: new DateTimeOffset(2028, 12, 31, 23, 59, 59, TimeSpan.Zero),
                nowUtc: nowUtc).Value;

            _dbContext.Licenses.Add(demoLicense);
            hasChanges = true;
            LogDemoLicenseSeeded(_logger, demoLicense.LicenseKey);
        }

        if (hasChanges)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        else
        {
            LogSeedAlreadyUpToDate(_logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded Bootstrap System Tenant ({TenantId}).")]
    private static partial void LogSystemTenantSeeded(ILogger logger, Guid tenantId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded Demo Tenant ({Slug}).")]
    private static partial void LogDemoTenantSeeded(ILogger logger, string slug);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded Demo License ({LicenseKey}).")]
    private static partial void LogDemoLicenseSeeded(ILogger logger, string licenseKey);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database seed is already up to date (idempotent no-op).")]
    private static partial void LogSeedAlreadyUpToDate(ILogger logger);
}
