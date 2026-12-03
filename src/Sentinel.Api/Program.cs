using System.Globalization;
using Scalar.AspNetCore;
using Sentinel.Api.Contracts;
using Sentinel.Api.Endpoints;
using Sentinel.Api.Infrastructure;
using Sentinel.Api.Middleware;
using Sentinel.Application;
using Sentinel.Infrastructure;
using Sentinel.Infrastructure.Persistence.Seeding;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, loggerConfiguration) =>
{
    string? seqUrl = context.Configuration["Serilog:SeqServerUrl"];

    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "SentinelLicense.Api")
        .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
        .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture);

    if (!string.IsNullOrWhiteSpace(seqUrl))
    {
        loggerConfiguration.WriteTo.Seq(
            serverUrl: seqUrl,
            formatProvider: CultureInfo.InvariantCulture);
    }
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddApplication();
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

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapDiagnosticsEndpoints();
}

app.MapGet("/health/live", () => Results.Ok(new LiveHealthResponse(
    Service: "SentinelLicense.Api",
    Status: "Healthy",
    TimestampUtc: DateTimeOffset.UtcNow)))
    .WithTags("Health");

await app.RunAsync();

public partial class Program;
