using System.ComponentModel.DataAnnotations;

namespace MusicBrainz.Infrastructure.MusicBrainz;

/// <summary>
/// Settings for calling the MusicBrainz web service. Bound from the "MusicBrainz" configuration section.
/// </summary>
public sealed class MusicBrainzOptions
{
    public const string SectionName = "MusicBrainz";

    /// <summary>Base address of the web service, ending with a slash.</summary>
    [Required]
    public Uri BaseAddress { get; set; } = new("https://musicbrainz.org/ws/2/");

    /// <summary>
    /// Application name, version and contact, as MusicBrainz requires, e.g.
    /// "MusicBrainzChallenge/1.0 ( you@example.com )". Requests without a meaningful
    /// User-Agent may be blocked.
    /// </summary>
    [Required]
    [MinLength(10)]
    public string UserAgent { get; set; } = string.Empty;

    /// <summary>
    /// Requests allowed per second across the whole application.
    /// MusicBrainz allows an average of one per second per IP address.
    /// </summary>
    [Range(1, 50)]
    public int RequestsPerSecond { get; set; } = 1;

    /// <summary>
    /// How many requests may wait for a rate-limit slot before new ones are rejected.
    /// Keep the wait (queue length / requests per second) under the resilience
    /// pipeline's 10-second attempt timeout.
    /// </summary>
    [Range(0, 100)]
    public int MaxQueuedRequests { get; set; } = 5;
}
