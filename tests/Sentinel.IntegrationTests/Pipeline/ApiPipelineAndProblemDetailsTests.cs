using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Sentinel.Api.Endpoints;
using Sentinel.Api.Middleware;
using Sentinel.Application.Features.Diagnostics;
using Shouldly;
using Xunit;

namespace Sentinel.IntegrationTests.Pipeline;

public sealed class ApiPipelineAndProblemDetailsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiPipelineAndProblemDetailsTests(WebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    [Fact]
    public async Task PostDiagnosticsEcho_ValidPayload_ReturnsHttp200AndEchoesCorrelationId()
    {
        using HttpClient client = _factory.CreateClient();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        const string customCorrelationId = "day04-corr-valid-001";
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/v1/diagnostics/echo", UriKind.Relative))
        {
            Content = JsonContent.Create(new EchoDiagnosticsRequest("Ping", 2))
        };
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, customCorrelationId);

        using HttpResponseMessage response = await client.SendAsync(request, cts.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).ShouldContain(customCorrelationId);

        EchoDiagnosticsResponse? payload = await response.Content.ReadFromJsonAsync<EchoDiagnosticsResponse>(cts.Token);
        payload.ShouldNotBeNull();
        payload.EchoedMessage.ShouldBe("Ping | Ping");
    }

    [Fact]
    public async Task PostDiagnosticsEcho_InvalidPayload_ReturnsHttp400ProblemDetailsWithFieldErrors()
    {
        using HttpClient client = _factory.CreateClient();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            new Uri("/api/v1/diagnostics/echo", UriKind.Relative),
            new EchoDiagnosticsRequest(string.Empty, 0),
            cts.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        string rawJson = await response.Content.ReadAsStringAsync(cts.Token);
        using JsonDocument doc = JsonDocument.Parse(rawJson);
        JsonElement root = doc.RootElement;

        root.GetProperty("status").GetInt32().ShouldBe(400);
        root.GetProperty("errorCode").GetString().ShouldBe("validation.failed");
        root.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();

        JsonElement errors = root.GetProperty("errors");
        errors.TryGetProperty("Message", out _).ShouldBeTrue();
        errors.TryGetProperty("RepeatCount", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task PostDiagnosticsThrow_UnhandledException_ReturnsHttp500ProblemDetailsWithZeroStackTraceLeak()
    {
        using HttpClient client = _factory.CreateClient();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        const string crashCorrelationId = "day04-kirma-500-seq-probe";
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/v1/diagnostics/throw", UriKind.Relative));
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, crashCorrelationId);

        using HttpResponseMessage response = await client.SendAsync(request, cts.Token);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).ShouldContain(crashCorrelationId);

        string rawJson = await response.Content.ReadAsStringAsync(cts.Token);

        // Security invariant: never leak exception class names or internal exception message to caller
        rawJson.ShouldNotContain("InvalidOperationException");
        rawJson.ShouldNotContain("Simulated unhandled infrastructure failure");

        using JsonDocument doc = JsonDocument.Parse(rawJson);
        JsonElement root = doc.RootElement;

        root.GetProperty("status").GetInt32().ShouldBe(500);
        root.GetProperty("errorCode").GetString().ShouldBe("server.unexpected_error");
        root.GetProperty("correlationId").GetString().ShouldBe(crashCorrelationId);
        root.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task GetOpenApiAndScalarUi_InDevelopment_ReturnHttp200Ok()
    {
        using HttpClient client = _factory.CreateClient();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        using HttpResponseMessage openApiResponse = await client.GetAsync(
            new Uri("/openapi/v1.json", UriKind.Relative),
            cts.Token);

        using HttpResponseMessage scalarResponse = await client.GetAsync(
            new Uri("/scalar/v1", UriKind.Relative),
            cts.Token);

        openApiResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        scalarResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
