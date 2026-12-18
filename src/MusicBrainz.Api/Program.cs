using Microsoft.AspNetCore.Http.Timeouts;
using MusicBrainz.Api.Artists;
using MusicBrainz.Api.ErrorHandling;
using MusicBrainz.Api.Security;
using MusicBrainz.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsDevelopment())
{
    // Structured logs for log aggregation outside local development.
    builder.Logging.AddJsonConsole();
}

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<MusicBrainzUnavailableExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    policy.WithOrigins(origins).WithMethods("GET").AllowAnyHeader();
}));

builder.Services.AddTrustedForwardedHeaders(builder.Configuration);
builder.Services.AddClientRateLimiting(builder.Configuration);

// Upper bound on how long any request may take, including waiting for a MusicBrainz
// rate-limit slot and retries. Requests that run over get a 504.
builder.Services.AddRequestTimeouts(options => options.DefaultPolicy = new RequestTimeoutPolicy
{
    Timeout = TimeSpan.FromSeconds(30),
    TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
});

builder.Services.AddMusicBrainzClient(builder.Configuration);

// In-memory cache for search suggestions. Entries are small (5 artists) and last 10
// minutes, and the per-client suggestion limit caps how fast new ones can be added.
builder.Services.AddHybridCache();

var app = builder.Build();

// Must run first so later middleware (rate limiting, logging) sees the real client IP.
app.UseForwardedHeaders();
// Before the exception handler, so error responses also get the security headers.
app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseRateLimiter();
app.UseRequestTimeouts();

if (app.Environment.IsDevelopment())
{
    // OpenAPI document at /openapi/v1.json
    app.MapOpenApi();
}

// Liveness: the process is up. Readiness has no external checks on purpose:
// probing MusicBrainz would use up the shared rate limit.
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");

app.MapArtistEndpoints();

await app.RunAsync();

/// <summary>Entry point. Partial so integration tests can reference it.</summary>
public partial class Program;
