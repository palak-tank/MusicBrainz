using System.Net;
using System.Threading.RateLimiting;
using MusicBrainz.Core.Abstractions;

namespace MusicBrainz.Infrastructure.MusicBrainz;

/// <summary>
/// Holds outgoing requests until the shared rate limiter allows them, so the whole
/// application stays within the MusicBrainz limit. Requests that cannot get a slot
/// because the queue is full get a 429 response without calling MusicBrainz.
/// Low-priority requests (marked with <see cref="SkipIfBusy"/>) never queue: they run
/// only if a slot is free right now and no other request is waiting.
/// </summary>
internal sealed class RateLimitingHandler(RateLimiter limiter) : DelegatingHandler
{
    /// <summary>
    /// Marks a request as low priority. If no slot is free, the handler throws
    /// <see cref="MusicBrainzUnavailableException"/> instead of returning 429, so the
    /// resilience pipeline neither retries it nor counts it towards the circuit breaker.
    /// </summary>
    public static readonly HttpRequestOptionsKey<bool> SkipIfBusy = new("MusicBrainz.SkipIfBusy");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Options.TryGetValue(SkipIfBusy, out var skipIfBusy) && skipIfBusy)
        {
            // AttemptAcquire does not queue, and with oldest-first queue processing it
            // fails while other requests are waiting, so it never jumps ahead of them.
            using var immediateLease = limiter.AttemptAcquire(permitCount: 1);
            if (!immediateLease.IsAcquired)
            {
                throw new MusicBrainzUnavailableException("MusicBrainz is busy; the low-priority request was skipped.");
            }

            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        using var lease = await limiter.AcquireAsync(permitCount: 1, cancellationToken).ConfigureAwait(false);

        if (!lease.IsAcquired)
        {
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests) { RequestMessage = request };
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
