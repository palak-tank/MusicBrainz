using System.Net;
using System.Threading.RateLimiting;
using MusicBrainz.Core.Abstractions;
using MusicBrainz.Infrastructure.MusicBrainz;
using MusicBrainz.UnitTests.TestDoubles;

namespace MusicBrainz.UnitTests.MusicBrainz;

public sealed class RateLimitingHandlerTests
{
    [Fact]
    public async Task Returns_429_without_calling_MusicBrainz_when_no_permit_is_available()
    {
        using var limiter = new ConcurrencyLimiter(new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 });
        using var heldLease = await limiter.AcquireAsync(1);
        var inner = new StubHttpMessageHandler(HttpStatusCode.OK);
        using var invoker = new HttpMessageInvoker(new RateLimitingHandler(limiter) { InnerHandler = inner });

        using var response = await invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "https://musicbrainz.test/"), CancellationToken.None);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Null(inner.LastRequest);
    }

    [Fact]
    public async Task Passes_the_request_through_when_a_permit_is_available()
    {
        using var limiter = new ConcurrencyLimiter(new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 0 });
        var inner = new StubHttpMessageHandler(HttpStatusCode.OK);
        using var invoker = new HttpMessageInvoker(new RateLimitingHandler(limiter) { InnerHandler = inner });

        using var response = await invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, "https://musicbrainz.test/"), CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(inner.LastRequest);
    }

    [Fact]
    public async Task Low_priority_request_fails_at_once_without_calling_MusicBrainz_when_no_permit_is_free()
    {
        // A queue is allowed, but a low-priority request must not use it.
        using var limiter = new ConcurrencyLimiter(new ConcurrencyLimiterOptions { PermitLimit = 1, QueueLimit = 5 });
        using var heldLease = await limiter.AcquireAsync(1);
        var inner = new StubHttpMessageHandler(HttpStatusCode.OK);
        using var invoker = new HttpMessageInvoker(new RateLimitingHandler(limiter) { InnerHandler = inner });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://musicbrainz.test/");
        request.Options.Set(RateLimitingHandler.SkipIfBusy, true);

        await Assert.ThrowsAsync<MusicBrainzUnavailableException>(
            () => invoker.SendAsync(request, CancellationToken.None));
        Assert.Null(inner.LastRequest);
    }

    [Fact]
    public async Task Low_priority_request_does_not_jump_ahead_of_queued_requests()
    {
        using var limiter = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = 2,
            TokensPerPeriod = 1,
            ReplenishmentPeriod = TimeSpan.FromHours(1),
            QueueLimit = 5,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = false,
        });
        using var first = limiter.AttemptAcquire(2);
        var queued = limiter.AcquireAsync(2); // waits until two tokens are free
        limiter.TryReplenish(); // one token is now free, but the queued request is first in line
        Assert.False(queued.IsCompleted);

        var inner = new StubHttpMessageHandler(HttpStatusCode.OK);
        using var invoker = new HttpMessageInvoker(new RateLimitingHandler(limiter) { InnerHandler = inner });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://musicbrainz.test/");
        request.Options.Set(RateLimitingHandler.SkipIfBusy, true);

        await Assert.ThrowsAsync<MusicBrainzUnavailableException>(
            () => invoker.SendAsync(request, CancellationToken.None));
        Assert.Null(inner.LastRequest);
    }
}
