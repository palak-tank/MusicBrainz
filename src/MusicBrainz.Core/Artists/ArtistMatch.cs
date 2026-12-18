namespace MusicBrainz.Core.Artists;

/// <summary>
/// An artist returned by a MusicBrainz search, with the relevance score MusicBrainz gave it.
/// </summary>
/// <param name="Id">The MusicBrainz identifier (MBID) of the artist.</param>
/// <param name="Name">The artist's display name.</param>
/// <param name="SortName">The name used for sorting, e.g. "Beatles, The".</param>
/// <param name="Disambiguation">Free text MusicBrainz uses to tell artists with the same name apart.</param>
/// <param name="Type">Person, Group, Orchestra, Choir, Character or Other.</param>
/// <param name="Country">ISO 3166-1 country code, when known.</param>
/// <param name="Score">Search relevance from 0 to 100.</param>
public sealed record ArtistMatch(
    Guid Id,
    string Name,
    string? SortName,
    string? Disambiguation,
    string? Type,
    string? Country,
    int Score);
