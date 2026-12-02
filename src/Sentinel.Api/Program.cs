using Sentinel.Api.Contracts;
using Sentinel.Infrastructure;
using Sentinel.Infrastructure.Persistence.Seeding;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

bool runSeedCommand = args.Contains("--seed", StringComparer.Ordinal);
bool seedOnStartup = app.Environment.IsDevelopment() &&
                     builder.Configuration.GetValue<bool>("Database:SeedOnStartup");

if (runSeedCommand || seedOnStartup)
{
    using IServiceScope scope = app.Services.CreateScope();
    DatabaseSeeder seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
    await seeder.SeedAsync(app.Lifetime.ApplicationStopping);

    if (runSeedCommand)
    {
        return;
    }
}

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
