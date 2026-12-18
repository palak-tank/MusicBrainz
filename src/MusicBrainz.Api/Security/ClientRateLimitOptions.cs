using System.ComponentModel.DataAnnotations;

namespace MusicBrainz.Api.Security;

/// <summary>
/// Limits how often one client (by IP address) may call the API. Bound from the
/// "RateLimiting" configuration section.
/// </summary>
public sealed class ClientRateLimitOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Requests allowed per client in each window.</summary>
    [Range(1, 10_000)]
    public int PermitLimit { get; set; } = 30;

    /// <summary>
    /// Suggestion requests allowed per client in each window. Counted separately from
    /// searches, because one typed name can send several suggestion requests. Most are
    /// answered from the cache and never reach MusicBrainz.
    /// </summary>
    [Range(1, 10_000)]
    public int SuggestionPermitLimit { get; set; } = 60;

    /// <summary>Length of the window in seconds.</summary>
    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;
}
