using MusicBrainz.Core.Artists;

namespace MusicBrainz.Core.Abstractions;

/// <summary>
/// Read-only access to the MusicBrainz web service.
/// </summary>
public interface IMusicBrainzClient
{
    /// <summary>
    /// Searches for artists by name, best matches first, one page at a time.
    /// </summary>
    /// <param name="name">The artist or band name to search for.</param>
    /// <param name="limit">The maximum number of results on the page (1 to 100).</param>
    /// <param name="offset">How many results to skip, for later pages (0 or more).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="MusicBrainzUnavailableException">MusicBrainz could not be reached or returned an error.</exception>
    Task<ArtistSearchPage> SearchArtistsAsync(string name, int limit, int offset, CancellationToken cancellationToken);

    /// <summary>
    /// Finds artists whose names start with what the user has typed so far, for search
    /// suggestions. The last word is treated as a prefix ("nirv" matches "Nirvana").
    /// This is low priority: it never waits for a rate-limit slot, so it cannot delay
    /// real searches. If no slot is free right now it fails straight away.
    /// </summary>
    /// <param name="text">The partial artist or band name.</param>
    /// <param name="limit">The maximum number of results (1 to 100).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <exception cref="MusicBrainzUnavailableException">MusicBrainz is busy, could not be reached or returned an error.</exception>
    Task<IReadOnlyList<ArtistMatch>> SuggestArtistsAsync(string text, int limit, CancellationToken cancellationToken);

    // TODO: add the releases lookup once Coles confirms what "single match" and "all releases" mean.
}
