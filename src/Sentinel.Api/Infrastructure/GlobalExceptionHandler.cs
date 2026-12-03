using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sentinel.Api.Middleware;

namespace Sentinel.Api.Infrastructure;

public sealed partial class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        ILogger<GlobalExceptionHandler> logger)
    {
        ArgumentNullException.ThrowIfNull(problemDetailsService);
        ArgumentNullException.ThrowIfNull(logger);

        _problemDetailsService = problemDetailsService;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        string traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        (int statusCode, string errorCode, string title, string detail, IDictionary<string, string[]>? validationErrors) =
            ClassifyException(exception);

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandledException(_logger, exception, httpContext.Request.Method, httpContext.Request.Path, traceId);
        }
        else
        {
            LogClientOrConcurrencyException(_logger, errorCode, statusCode, httpContext.Request.Path, traceId);
        }

        httpContext.Response.StatusCode = statusCode;

        ProblemDetails problemDetails = new()
        {
            Type = $"https://docs.sentinellicense.dev/errors/{errorCode}",
            Title = title,
            Status = statusCode,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        problemDetails.Extensions["errorCode"] = errorCode;
        problemDetails.Extensions["traceId"] = traceId;

        if (httpContext.Items.TryGetValue(CorrelationIdMiddleware.HeaderName, out object? correlationObj) &&
            correlationObj is string correlationId)
        {
            problemDetails.Extensions["correlationId"] = correlationId;
        }

        if (validationErrors is not null)
        {
            problemDetails.Extensions["errors"] = validationErrors;
        }

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });
    }

    private static (int StatusCode, string ErrorCode, string Title, string Detail, IDictionary<string, string[]>? ValidationErrors)
        ClassifyException(Exception exception) =>
        exception switch
        {
            ValidationException validationEx => (
                StatusCodes.Status400BadRequest,
                "validation.failed",
                "Validation Error",
                "One or more validation errors occurred.",
                validationEx.Errors
                    .GroupBy(x => x.PropertyName, StringComparer.Ordinal)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Select(e => e.ErrorMessage).Distinct(StringComparer.Ordinal).ToArray(),
                        StringComparer.Ordinal)),

            BadHttpRequestException => (
                StatusCodes.Status400BadRequest,
                "request.malformed",
                "Malformed HTTP Request",
                "The request payload could not be parsed or is missing required parameters.",
                null),

            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "concurrency.conflict",
                "Optimistic Concurrency Conflict",
                "The target resource was modified by another concurrent operation. Refresh and retry.",
                null),

            _ => (
                StatusCodes.Status500InternalServerError,
                "server.unexpected_error",
                "Internal Server Error",
                "An unexpected error occurred while processing the request.",
                null)
        };

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Unhandled exception on {Method} {Path} (TraceId: {TraceId})")]
    private static partial void LogUnhandledException(
        ILogger logger,
        Exception exception,
        string method,
        string path,
        string traceId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Request exception mapped to {ErrorCode} (HTTP {StatusCode}) on {Path} (TraceId: {TraceId})")]
    private static partial void LogClientOrConcurrencyException(
        ILogger logger,
        string errorCode,
        int statusCode,
        string path,
        string traceId);
}
