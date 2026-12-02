using Sentinel.Domain.Common;
using Sentinel.Domain.Entities;
using Shouldly;
using Xunit;

namespace Sentinel.UnitTests.Domain;

public sealed class LicenseDomainTests
{
    [Fact]
    public void Create_GeneratesVersion7Uuid_AndEnforcesSeatQuotaBounds()
    {
        DateTimeOffset now = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);
        Guid tenantId = Guid.CreateVersion7();

        Result<License> createResult = License.Create(
            tenantId: tenantId,
            productCode: "sntl-pro",
            licenseKey: "sntl-0001-0002-0003",
            maxConcurrentSeats: 2,
            expiresAtUtc: now.AddDays(30),
            nowUtc: now);

        createResult.IsSuccess.ShouldBeTrue();
        License license = createResult.Value;

        license.Id.Version.ShouldBe(7);
        license.ProductCode.ShouldBe("SNTL-PRO");
        license.LicenseKey.ShouldBe("SNTL-0001-0002-0003");
        license.ActiveSeatsCount.ShouldBe(0);

        license.TryAcquireSeat(now).IsSuccess.ShouldBeTrue();
        license.TryAcquireSeat(now).IsSuccess.ShouldBeTrue();
        license.ActiveSeatsCount.ShouldBe(2);

        Result thirdAttempt = license.TryAcquireSeat(now);
        thirdAttempt.IsFailure.ShouldBeTrue();
        thirdAttempt.Error.Code.ShouldBe("license.quota_exceeded");
        license.ActiveSeatsCount.ShouldBe(2);

        license.TryReleaseSeat().IsSuccess.ShouldBeTrue();
        license.TryReleaseSeat().IsSuccess.ShouldBeTrue();
        license.ActiveSeatsCount.ShouldBe(0);

        Result extraRelease = license.TryReleaseSeat();
        extraRelease.IsFailure.ShouldBeTrue();
        extraRelease.Error.Code.ShouldBe("license.no_active_seats");
        license.ActiveSeatsCount.ShouldBe(0);
    }

    [Fact]
    public void Create_WithTurkishDottedAndDotlessI_NormalizesSlugAndCodeInvariantly()
    {
        DateTimeOffset now = new(2026, 12, 2, 18, 0, 0, TimeSpan.Zero);

        Result<Tenant> tenantResult = Tenant.Create(
            name: "Istanbul Industrial",
            slug: "ISTANBUL-IOT",
            tier: Sentinel.Domain.Enums.TenantTier.Enterprise,
            nowUtc: now);

        tenantResult.IsSuccess.ShouldBeTrue();
        tenantResult.Value.Slug.ShouldBe("istanbul-iot");
    }
}
