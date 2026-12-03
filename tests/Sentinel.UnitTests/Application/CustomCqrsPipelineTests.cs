using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sentinel.Application;
using Sentinel.Application.Common.Messaging;
using Sentinel.Application.Features.Diagnostics;
using Sentinel.Domain.Common;
using Shouldly;
using Xunit;

namespace Sentinel.UnitTests.Application;

public sealed class CustomCqrsPipelineTests
{
    [Fact]
    public async Task DispatchAsync_ValidCommand_ExecutesPipelineAndReturnsSuccess()
    {
        ServiceCollection services = new();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddApplication();

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        IRequestDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        Result<EchoDiagnosticsResponse> result = await dispatcher.DispatchAsync(
            new EchoDiagnosticsCommand("Sentinel", 3),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.EchoedMessage.ShouldBe("Sentinel | Sentinel | Sentinel");
        result.Value.RepeatCount.ShouldBe(3);
    }

    [Fact]
    public async Task DispatchAsync_InvalidCommand_ShortCircuitsWithValidationErrors()
    {
        ServiceCollection services = new();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddApplication();

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        IRequestDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();

        Result<EchoDiagnosticsResponse> result = await dispatcher.DispatchAsync(
            new EchoDiagnosticsCommand(string.Empty, 99),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Kind.ShouldBe(ErrorKind.Validation);
        result.Error.Code.ShouldBe("validation.failed");
        result.Error.ValidationErrors.ShouldNotBeNull();
        result.Error.ValidationErrors.ShouldContainKey("Message");
        result.Error.ValidationErrors.ShouldContainKey("RepeatCount");
    }

    [Fact]
    public async Task DispatchAsync_MultipleBehaviors_ExecutesOuterToInnerOrder()
    {
        List<string> callOrder = [];

        ServiceCollection services = new();
        services.AddScoped<IRequestHandler<ProbeCommand, Result>>(_ => new ProbeCommandHandler(callOrder));
        services.AddScoped<IPipelineBehavior<ProbeCommand, Result>>(_ => new RecordingBehavior("Outer", callOrder));
        services.AddScoped<IPipelineBehavior<ProbeCommand, Result>>(_ => new RecordingBehavior("Inner", callOrder));
        services.AddScoped<IRequestDispatcher, RequestDispatcher>();

        await using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        IRequestDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IRequestDispatcher>();
        Result result = await dispatcher.DispatchAsync(new ProbeCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        callOrder.ShouldBe(["Outer:Before", "Inner:Before", "Handler", "Inner:After", "Outer:After"]);
    }

    private sealed record ProbeCommand : ICommand;

    private sealed class ProbeCommandHandler(List<string> log) : IRequestHandler<ProbeCommand, Result>
    {
        public Task<Result> HandleAsync(ProbeCommand request, CancellationToken cancellationToken)
        {
            log.Add("Handler");
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class RecordingBehavior(string name, List<string> log) : IPipelineBehavior<ProbeCommand, Result>
    {
        public async Task<Result> HandleAsync(
            ProbeCommand request,
            RequestHandlerContinuation<Result> next,
            CancellationToken cancellationToken)
        {
            log.Add($"{name}:Before");
            Result result = await next(cancellationToken);
            log.Add($"{name}:After");
            return result;
        }
    }
}
