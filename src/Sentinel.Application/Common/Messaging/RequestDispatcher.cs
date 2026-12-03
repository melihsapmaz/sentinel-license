using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Sentinel.Domain.Common;

namespace Sentinel.Application.Common.Messaging;

public sealed class RequestDispatcher : IRequestDispatcher
{
    private static readonly ConcurrentDictionary<Type, object> WrapperCache = new();
    private readonly IServiceProvider _serviceProvider;

    public RequestDispatcher(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        _serviceProvider = serviceProvider;
    }

    public Task<TResponse> DispatchAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken)
        where TResponse : Result, IResultFactory<TResponse>
    {
        ArgumentNullException.ThrowIfNull(request);

        Type requestType = request.GetType();
        var wrapper = (RequestHandlerWrapper<TResponse>)WrapperCache.GetOrAdd(
            requestType,
            static t =>
            {
                Type wrapperType = typeof(RequestHandlerWrapperImpl<,>).MakeGenericType(t, typeof(TResponse));
                return Activator.CreateInstance(wrapperType)
                    ?? throw new InvalidOperationException($"Could not create dispatcher wrapper for '{t.Name}'.");
            });

        return wrapper.HandleAsync(request, _serviceProvider, cancellationToken);
    }

    private abstract class RequestHandlerWrapper<TResponse>
        where TResponse : Result, IResultFactory<TResponse>
    {
        public abstract Task<TResponse> HandleAsync(
            IRequest<TResponse> request,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken);
    }

    private sealed class RequestHandlerWrapperImpl<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
        where TRequest : IRequest<TResponse>
        where TResponse : Result, IResultFactory<TResponse>
    {
        public override Task<TResponse> HandleAsync(
            IRequest<TResponse> request,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken)
        {
            TRequest typedRequest = (TRequest)request;

            IRequestHandler<TRequest, TResponse> handler =
                serviceProvider.GetRequiredService<IRequestHandler<TRequest, TResponse>>();

            IPipelineBehavior<TRequest, TResponse>[] behaviors =
                serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>().ToArray();

            RequestHandlerContinuation<TResponse> pipeline = ct => handler.HandleAsync(typedRequest, ct);

            for (int i = behaviors.Length - 1; i >= 0; i--)
            {
                IPipelineBehavior<TRequest, TResponse> currentBehavior = behaviors[i];
                RequestHandlerContinuation<TResponse> next = pipeline;
                pipeline = ct => currentBehavior.HandleAsync(typedRequest, next, ct);
            }

            return pipeline(cancellationToken);
        }
    }
}
