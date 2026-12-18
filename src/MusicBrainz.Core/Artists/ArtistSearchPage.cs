namespace MusicBrainz.Core.Artists;

/// <summary>One page of artist search results.</summary>
/// <param name="Artists">The artists on this page, best match first.</param>
/// <param name="Total">How many artists matched in total, across all pages.</param>
public sealed record ArtistSearchPage(IReadOnlyList<ArtistMatch> Artists, int Total);
