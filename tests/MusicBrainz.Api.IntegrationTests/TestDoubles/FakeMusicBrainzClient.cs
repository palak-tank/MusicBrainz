using MusicBrainz.Core.Abstractions;
using MusicBrainz.Core.Artists;

namespace MusicBrainz.Api.IntegrationTests.TestDoubles;

/// <summary>In-memory stand-in so integration tests never call the real MusicBrainz.</summary>
internal sealed class FakeMusicBrainzClient : IMusicBrainzClient
{
    public IReadOnlyList<ArtistMatch> Artists { get; set; } = [];

    public bool IsUnavailable { get; set; }

    public Task<ArtistSearchPage> SearchArtistsAsync(string name, int limit, int offset, CancellationToken cancellationToken)
    {
        if (IsUnavailable)
        {
            throw new MusicBrainzUnavailableException("Simulated outage.");
        }

        return Task.FromResult(new ArtistSearchPage(Artists.Skip(offset).Take(limit).ToList(), Artists.Count));
    }

    /// <summary>How many times suggestions were requested, to check caching.</summary>
    public int SuggestionCalls => _suggestionCalls;

    private int _suggestionCalls;

    public Task<IReadOnlyList<ArtistMatch>> SuggestArtistsAsync(string text, int limit, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _suggestionCalls);
        if (IsUnavailable)
        {
            throw new MusicBrainzUnavailableException("Simulated outage.");
        }

        return Task.FromResult<IReadOnlyList<ArtistMatch>>(Artists.Take(limit).ToList());
    }
}
