using System.Threading.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MusicBrainz.Core.Abstractions;
using MusicBrainz.Infrastructure.MusicBrainz;

namespace MusicBrainz.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the MusicBrainz client with its settings, a shared rate limiter and the
    /// standard resilience pipeline (timeouts, retries with backoff, circuit breaker).
    /// </summary>
    public static IServiceCollection AddMusicBrainzClient(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MusicBrainzOptions>()
            .Bind(configuration.GetSection(MusicBrainzOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // One limiter for the whole process: HttpClientFactory recycles handlers,
        // so the limiter must not live inside a handler instance.
        services.AddSingleton<RateLimiter>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MusicBrainzOptions>>().Value;
            return new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
            {
                TokenLimit = options.RequestsPerSecond,
                TokensPerPeriod = options.RequestsPerSecond,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = options.MaxQueuedRequests,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true,
            });
        });
        services.AddTransient<RateLimitingHandler>();

        var httpClientBuilder = services.AddHttpClient<IMusicBrainzClient, MusicBrainzClient>((sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<MusicBrainzOptions>>().Value;
            client.BaseAddress = options.BaseAddress;
            client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        });

        // Handlers run in the order they are added. Resilience goes first (outermost)
        // so every retry passes through the rate limiter again.
        httpClientBuilder.AddStandardResilienceHandler();
        httpClientBuilder.AddHttpMessageHandler<RateLimitingHandler>();

        return services;
    }
}
