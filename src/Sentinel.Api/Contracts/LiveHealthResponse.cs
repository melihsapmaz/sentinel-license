namespace Sentinel.Api.Contracts;

public sealed record LiveHealthResponse(
    string Service,
    string Status,
    DateTimeOffset TimestampUtc);
