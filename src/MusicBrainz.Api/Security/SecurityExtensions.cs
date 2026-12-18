using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace MusicBrainz.Api.Security;

public static class SecurityExtensions
{
    /// <summary>Name of the rate-limiting policy applied to the public endpoints.</summary>
    public const string PerClientPolicy = "per-client";

    /// <summary>Name of the rate-limiting policy applied to search suggestions.</summary>
    public const string SuggestionsPerClientPolicy = "suggestions-per-client";

    /// <summary>
    /// Limits each client IP address to a fixed number of requests per window, so one
    /// caller cannot use up the shared MusicBrainz budget (1 request per second) for
    /// everyone else. Rejected requests get a 429 Problem Details response with Retry-After.
    /// </summary>
    public static IServiceCollection AddClientRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ClientRateLimitOptions>()
            .Bind(configuration.GetSection(ClientRateLimitOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Each policy keeps its own buckets, so suggestions never use up the search limit.
            options.AddPolicy(PerClientPolicy, httpContext => PerClientPartition(httpContext, limits => limits.PermitLimit));
            options.AddPolicy(SuggestionsPerClientPolicy, httpContext =>
                PerClientPartition(httpContext, limits => limits.SuggestionPermitLimit));

            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetails.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails =
                    {
                        Type = "https://tools.ietf.org/html/rfc6585#section-4",
                        Title = "Too many requests.",
                        Detail = "You have sent too many requests. Please wait before trying again.",
                        Status = StatusCodes.Status429TooManyRequests,
                    },
                });
            };
        });

        return services;
    }

    private static RateLimitPartition<string> PerClientPartition(
        HttpContext httpContext,
        Func<ClientRateLimitOptions, int> permitLimit)
    {
        // Read from the request's services so tests can override the limits. The limiter
        // for each client is created once and cached, so changes need a restart.
        var limits = httpContext.RequestServices.GetRequiredService<IOptions<ClientRateLimitOptions>>().Value;
        var clientKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(clientKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit(limits),
            Window = TimeSpan.FromSeconds(limits.WindowSeconds),
            QueueLimit = 0,
        });
    }

    /// <summary>
    /// Reads the real client IP and scheme from X-Forwarded-* headers, but only when the
    /// request comes from a trusted proxy network listed in "ForwardedHeaders:KnownProxyNetworks".
    /// Without this, everyone behind a load balancer would share one rate-limit bucket;
    /// trusting the header from anywhere would let clients fake their IP address.
    /// </summary>
    public static IServiceCollection AddTrustedForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        var networks = configuration.GetSection("ForwardedHeaders:KnownProxyNetworks").Get<string[]>() ?? [];

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });

        return services;
    }

    /// <summary>
    /// Adds response headers that stop browsers from guessing content types or framing
    /// API responses. The front end's own headers (including its Content-Security-Policy)
    /// are set by nginx.
    /// The headers are added just before the response starts, so they survive the
    /// Response.Clear() that the exception handler and request timeouts perform before
    /// writing their 500, 503 and 504 responses. Register this before UseExceptionHandler.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(static state =>
            {
                var headers = ((HttpResponse)state).Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                return Task.CompletedTask;
            }, context.Response);
            return next(context);
        });
}
