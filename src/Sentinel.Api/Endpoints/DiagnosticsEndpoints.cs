using Sentinel.Api.Extensions;
using Sentinel.Application.Common.Messaging;
using Sentinel.Application.Features.Diagnostics;
using Sentinel.Domain.Common;

namespace Sentinel.Api.Endpoints;

public sealed record EchoDiagnosticsRequest(string Message, int RepeatCount);

public static class DiagnosticsEndpoints
{
    public static IEndpointRouteBuilder MapDiagnosticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        RouteGroupBuilder group = endpoints
            .MapGroup("/api/v1/diagnostics")
            .WithTags("Diagnostics (Dev Only)");

        group.MapPost("/echo", async (
            EchoDiagnosticsRequest request,
            IRequestDispatcher dispatcher,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            EchoDiagnosticsCommand command = new(request.Message, request.RepeatCount);
            Result<EchoDiagnosticsResponse> result = await dispatcher.DispatchAsync(command, cancellationToken);

            return result.IsSuccess
                ? Results.Ok(result.Value)
                : result.ToProblemResult(httpContext);
        });

        group.MapPost("/throw", () =>
        {
            throw new InvalidOperationException(
                "Simulated unhandled infrastructure failure for Day 04 ProblemDetails & Seq break-test.");
        });

        return endpoints;
    }
}
