using System.Diagnostics;
using Sentinel.Api.Middleware;
using Sentinel.Domain.Common;

namespace Sentinel.Api.Extensions;

public static class ResultProblemDetailsExtensions
{
    public static IResult ToProblemResult(this Result result, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(httpContext);

        if (result.IsSuccess)
        {
            throw new InvalidOperationException("Cannot convert a successful Result to RFC 7807 ProblemDetails.");
        }

        Error error = result.Error;
        (int statusCode, string title) = MapStatusAndTitle(error.Kind);
        string traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        Dictionary<string, object?> extensions = new(StringComparer.Ordinal)
        {
            ["errorCode"] = error.Code,
            ["traceId"] = traceId
        };

        if (httpContext.Items.TryGetValue(CorrelationIdMiddleware.HeaderName, out object? correlationId) &&
            correlationId is string correlationIdString)
        {
            extensions["correlationId"] = correlationIdString;
        }

        if (error.ValidationErrors is { Count: > 0 })
        {
            extensions["errors"] = error.ValidationErrors;
        }

        return Results.Problem(
            detail: error.Message,
            instance: httpContext.Request.Path,
            statusCode: statusCode,
            title: title,
            type: $"https://docs.sentinellicense.dev/errors/{error.Code}",
            extensions: extensions);
    }

    private static (int StatusCode, string Title) MapStatusAndTitle(ErrorKind kind) =>
        kind switch
        {
            ErrorKind.Validation => (StatusCodes.Status400BadRequest, "Validation Error"),
            ErrorKind.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ErrorKind.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            ErrorKind.NotFound => (StatusCodes.Status404NotFound, "Resource Not Found"),
            ErrorKind.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            ErrorKind.Unprocessable => (StatusCodes.Status422UnprocessableEntity, "Unprocessable Entity"),
            _ => (StatusCodes.Status500InternalServerError, "Internal Server Error")
        };
}
