using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using Xunit;

namespace Sentinel.IntegrationTests.Smoke;

public sealed class ApiHostSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiHostSmokeTests(WebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    [Fact]
    public async Task GetHealthLive_WhenHostBoots_ReturnsHttp200Ok()
    {
        using HttpClient client = _factory.CreateClient();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/health/live", UriKind.Relative),
            cts.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
