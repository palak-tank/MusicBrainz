using MusicBrainz.Core.Artists;

namespace MusicBrainz.Api.Artists;

// Public response contracts. Kept separate from the Core models so the API shape
// can stay stable when the domain changes.

/// <summary>One page of an artist search.</summary>
/// <param name="Query">The name that was searched for, trimmed.</param>
/// <param name="Artists">Matching artists on this page, best match first.</param>
/// <param name="Total">How many artists matched in total, across all pages.</param>
/// <param name="Offset">How many results were skipped before this page.</param>
/// <param name="Limit">The page size that was asked for.</param>
public sealed record ArtistSearchResponse(
    string Query,
    IReadOnlyList<ArtistResponse> Artists,
    int Total,
    int Offset,
    int Limit);

/// <summary>Search-as-you-type suggestions.</summary>
/// <param name="Query">The text the suggestions are for, trimmed.</param>
/// <param name="Artists">Up to five suggested artists, best match first.</param>
public sealed record ArtistSuggestionsResponse(string Query, IReadOnlyList<ArtistResponse> Artists);

/// <summary>An artist that matched the search.</summary>
public sealed record ArtistResponse(
    Guid Id,
    string Name,
    string? Disambiguation,
    string? Type,
    string? Country,
    int Score)
{
    public static ArtistResponse From(ArtistMatch match) =>
        new(match.Id, match.Name, match.Disambiguation, match.Type, match.Country, match.Score);
}
