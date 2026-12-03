using FluentValidation;
using Sentinel.Application.Common.Messaging;
using Sentinel.Domain.Common;

namespace Sentinel.Application.Features.Diagnostics;

public sealed record EchoDiagnosticsCommand(string Message, int RepeatCount)
    : ICommand<EchoDiagnosticsResponse>;

public sealed record EchoDiagnosticsResponse(
    string EchoedMessage,
    int RepeatCount,
    DateTimeOffset ProcessedAtUtc);

public sealed class EchoDiagnosticsCommandValidator : AbstractValidator<EchoDiagnosticsCommand>
{
    public EchoDiagnosticsCommandValidator()
    {
        RuleFor(x => x.Message)
            .NotEmpty()
            .WithMessage("Message cannot be empty.")
            .MaximumLength(120)
            .WithMessage("Message must not exceed 120 characters.");

        RuleFor(x => x.RepeatCount)
            .InclusiveBetween(1, 10)
            .WithMessage("RepeatCount must be between 1 and 10.");
    }
}

public sealed class EchoDiagnosticsCommandHandler
    : IRequestHandler<EchoDiagnosticsCommand, Result<EchoDiagnosticsResponse>>
{
    public Task<Result<EchoDiagnosticsResponse>> HandleAsync(
        EchoDiagnosticsCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        string repeated = string.Join(" | ", Enumerable.Repeat(request.Message.Trim(), request.RepeatCount));

        EchoDiagnosticsResponse response = new(
            EchoedMessage: repeated,
            RepeatCount: request.RepeatCount,
            ProcessedAtUtc: DateTimeOffset.UtcNow);

        return Task.FromResult(Result.Success(response));
    }
}
