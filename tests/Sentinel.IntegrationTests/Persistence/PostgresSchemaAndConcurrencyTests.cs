using Microsoft.EntityFrameworkCore;
using Npgsql;
using Sentinel.Domain.Entities;
using Sentinel.Domain.Enums;
using Sentinel.Infrastructure.Persistence;
using Shouldly;
using Xunit;

namespace Sentinel.IntegrationTests.Persistence;

public sealed class PostgresSchemaAndConcurrencyTests
{
    private const string ConnectionString =
        "Host=localhost;Port=5432;Database=sentinel_license;Username=sentinel;Password=sentinel_dev_pwd";

    private static AppDbContext CreateDbContext()
    {
        DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public async Task DuplicateSlugAndLicenseKey_WhenSaved_ThrowUniqueConstraintViolation23505()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string uniqueSlug = $"kirma-slug-{Guid.CreateVersion7():N}"[..30];
        string uniqueLicenseKey = $"SNTL-{Guid.CreateVersion7().ToString("N")[..12].ToUpperInvariant()}";

        await using AppDbContext setupDb = CreateDbContext();
        await using var tx = await setupDb.Database.BeginTransactionAsync(cts.Token);

        Tenant firstTenant = Tenant.Create("First Tenant", uniqueSlug, TenantTier.Standard, now).Value;
        License firstLicense = License.Create(
            firstTenant.Id,
            "SENTINEL-CORE",
            uniqueLicenseKey,
            maxConcurrentSeats: 3,
            expiresAtUtc: now.AddDays(30),
            nowUtc: now).Value;

        setupDb.Tenants.Add(firstTenant);
        setupDb.Licenses.Add(firstLicense);
        await setupDb.SaveChangesAsync(cts.Token);

        // 1) Duplicate Slug attempt
        Tenant duplicateSlugTenant = Tenant.Create("Second Tenant", uniqueSlug, TenantTier.Standard, now).Value;
        setupDb.Tenants.Add(duplicateSlugTenant);

        DbUpdateException slugEx = await Should.ThrowAsync<DbUpdateException>(
            () => setupDb.SaveChangesAsync(cts.Token));

        PostgresException slugPgEx = slugEx.InnerException.ShouldBeOfType<PostgresException>();
        slugPgEx.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        slugPgEx.ConstraintName.ShouldBe("ux_tenants_slug");

        await tx.RollbackAsync(cts.Token);

        // 2) Duplicate LicenseKey attempt in fresh transaction
        await using AppDbContext keyDb = CreateDbContext();
        await using var tx2 = await keyDb.Database.BeginTransactionAsync(cts.Token);

        Tenant hostTenant = Tenant.Create("Host Tenant", $"{uniqueSlug}-2", TenantTier.Standard, now).Value;
        License licA = License.Create(hostTenant.Id, "PRO", uniqueLicenseKey, 2, now.AddDays(10), now).Value;
        License licB = License.Create(hostTenant.Id, "PRO", uniqueLicenseKey, 5, now.AddDays(10), now).Value;

        keyDb.Tenants.Add(hostTenant);
        keyDb.Licenses.AddRange(licA, licB);

        DbUpdateException keyEx = await Should.ThrowAsync<DbUpdateException>(
            () => keyDb.SaveChangesAsync(cts.Token));

        PostgresException keyPgEx = keyEx.InnerException.ShouldBeOfType<PostgresException>();
        keyPgEx.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
        keyPgEx.ConstraintName.ShouldBe("ux_licenses_key");

        await tx2.RollbackAsync(cts.Token);
    }

    [Fact]
    public async Task SeatCountExceedingQuotaViaRawSql_ViolatesDatabaseCheckConstraint23514()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string uniqueSlug = $"check-test-{Guid.CreateVersion7():N}"[..28];
        string uniqueKey = $"SNTL-{Guid.CreateVersion7().ToString("N")[..12].ToUpperInvariant()}";

        await using AppDbContext db = CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(cts.Token);

        Tenant tenant = Tenant.Create("Check Guard Tenant", uniqueSlug, TenantTier.Standard, now).Value;
        License license = License.Create(tenant.Id, "PRO", uniqueKey, maxConcurrentSeats: 2, now.AddDays(10), now).Value;

        db.Tenants.Add(tenant);
        db.Licenses.Add(license);
        await db.SaveChangesAsync(cts.Token);

        PostgresException checkEx = await Should.ThrowAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"Licenses\" SET \"ActiveSeatsCount\" = 3 WHERE \"Id\" = {license.Id}",
                cts.Token));

        checkEx.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        checkEx.ConstraintName.ShouldBe("ck_licenses_seats_bounds");

        await tx.RollbackAsync(cts.Token);
    }

    [Fact]
    public async Task ConcurrentLicenseModification_WithPostgreSqlXminToken_ThrowsDbUpdateConcurrencyException()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string uniqueSlug = $"xmin-test-{Guid.CreateVersion7():N}"[..28];
        string uniqueKey = $"SNTL-{Guid.CreateVersion7().ToString("N")[..12].ToUpperInvariant()}";

        Guid createdTenantId;
        Guid createdLicenseId;

        await using (AppDbContext seedContext = CreateDbContext())
        {
            Tenant tenant = Tenant.Create("Xmin Concurrency Tenant", uniqueSlug, TenantTier.Enterprise, now).Value;
            License license = License.Create(tenant.Id, "PRO", uniqueKey, maxConcurrentSeats: 4, now.AddDays(30), now).Value;

            seedContext.Tenants.Add(tenant);
            seedContext.Licenses.Add(license);
            await seedContext.SaveChangesAsync(cts.Token);

            createdTenantId = tenant.Id;
            createdLicenseId = license.Id;
        }

        try
        {
            await using AppDbContext adminContextA = CreateDbContext();
            await using AppDbContext adminContextB = CreateDbContext();

            License licenseInA = await adminContextA.Licenses.SingleAsync(x => x.Id == createdLicenseId, cts.Token);
            License licenseInB = await adminContextB.Licenses.SingleAsync(x => x.Id == createdLicenseId, cts.Token);

            // Both contexts loaded identical PostgreSQL xmin version
            licenseInA.Version.ShouldBe(licenseInB.Version);

            // Admin A suspends first -> commits and advances PostgreSQL xmin
            licenseInA.Suspend();
            await adminContextA.SaveChangesAsync(cts.Token);

            // Admin B tries to revoke stale snapshot -> xmin mismatch throws DbUpdateConcurrencyException
            licenseInB.Revoke();
            await Should.ThrowAsync<DbUpdateConcurrencyException>(
                () => adminContextB.SaveChangesAsync(cts.Token));
        }
        finally
        {
            await using AppDbContext cleanupContext = CreateDbContext();
            await cleanupContext.Licenses.Where(x => x.Id == createdLicenseId).ExecuteDeleteAsync(cts.Token);
            await cleanupContext.Tenants.Where(x => x.Id == createdTenantId).ExecuteDeleteAsync(cts.Token);
        }
    }
}
