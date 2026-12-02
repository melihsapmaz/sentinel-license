using Sentinel.Api.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health/live", () => Results.Ok(new LiveHealthResponse(
    Service: "SentinelLicense.Api",
    Status: "Healthy",
    TimestampUtc: DateTimeOffset.UtcNow)));

await app.RunAsync();

public partial class Program;
