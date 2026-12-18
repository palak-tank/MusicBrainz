using System.Text.Json.Serialization;

namespace MusicBrainz.Infrastructure.MusicBrainz.Contracts;

// Shapes of the MusicBrainz JSON responses. They stay internal so the rest of the
// application only ever sees the Core models.

internal sealed record ArtistSearchResponse(
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("offset")] int Offset,
    [property: JsonPropertyName("artists")] IReadOnlyList<ArtistDto>? Artists);

internal sealed record ArtistDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("sort-name")] string? SortName,
    [property: JsonPropertyName("disambiguation")] string? Disambiguation,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("country")] string? Country,
    [property: JsonPropertyName("score")] int Score);
