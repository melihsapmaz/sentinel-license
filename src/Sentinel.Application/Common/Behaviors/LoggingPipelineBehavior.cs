using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sentinel.Application.Common.Messaging;
using Sentinel.Domain.Common;

namespace Sentinel.Application.Common.Behaviors;

public sealed partial class LoggingPipelineBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, IResultFactory<TResponse>
{
    private readonly ILogger<LoggingPipelineBehavior<TRequest, TResponse>> _logger;

    public LoggingPipelineBehavior(ILogger<LoggingPipelineBehavior<TRequest, TResponse>> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public async Task<TResponse> HandleAsync(
        TRequest request,
        RequestHandlerContinuation<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(next);

        string requestName = typeof(TRequest).Name;
        long startTimestamp = Stopwatch.GetTimestamp();

        LogHandlingRequest(_logger, requestName);

        TResponse response = await next(cancellationToken);
        double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

        if (response.IsSuccess)
        {
            LogRequestSucceeded(_logger, requestName, elapsedMs);
        }
        else
        {
            LogRequestFailed(
                _logger,
                requestName,
                response.Error.Code,
                response.Error.Kind.ToString(),
                elapsedMs);
        }

        return response;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Executing CQRS request {RequestName}")]
    private static partial void LogHandlingRequest(ILogger logger, string requestName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Completed CQRS request {RequestName} successfully in {ElapsedMs:0.00} ms")]
    private static partial void LogRequestSucceeded(ILogger logger, string requestName, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "CQRS request {RequestName} returned domain/validation failure {ErrorCode} ({ErrorKind}) in {ElapsedMs:0.00} ms")]
    private static partial void LogRequestFailed(
        ILogger logger,
        string requestName,
        string errorCode,
        string errorKind,
        double elapsedMs);
}
