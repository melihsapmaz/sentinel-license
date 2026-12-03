using System.Diagnostics;
using Serilog.Context;

namespace Sentinel.Api.Middleware;

public sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxHeaderLength = 64;

    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(next);
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        string correlationId = ResolveCorrelationId(context, traceId);

        context.Items[HeaderName] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("TraceId", traceId))
        {
            await _next(context);
        }
    }

    private static string ResolveCorrelationId(HttpContext context, string fallbackTraceId)
    {
        if (context.Request.Headers.TryGetValue(HeaderName, out var values))
        {
            string? candidate = values.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(candidate) && candidate.Length <= MaxHeaderLength)
            {
                return candidate.Trim();
            }
        }

        return fallbackTraceId;
    }
}
