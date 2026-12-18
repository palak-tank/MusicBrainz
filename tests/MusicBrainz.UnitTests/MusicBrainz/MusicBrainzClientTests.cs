using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using MusicBrainz.Core.Abstractions;
using MusicBrainz.Infrastructure.MusicBrainz;
using MusicBrainz.UnitTests.TestDoubles;

namespace MusicBrainz.UnitTests.MusicBrainz;

public sealed class MusicBrainzClientTests
{
    private const string NirvanaSearchJson = """
        {
          "created": "2026-12-17T00:00:00.000Z",
          "count": 2,
          "offset": 0,
          "artists": [
            {
              "id": "5b11f4ce-a62d-471e-81fc-a69a8278c7da",
              "type": "Group",
              "score": 100,
              "name": "Nirvana",
              "sort-name": "Nirvana",
              "country": "US",
              "disambiguation": "90s US grunge band"
            },
            {
              "id": "9282c8b4-ca0b-4c6b-b7e3-4f7762dfc4d6",
              "type": "Group",
              "score": 100,
              "name": "Nirvana",
              "sort-name": "Nirvana",
              "country": "GB",
              "disambiguation": "60s band from the UK"
            }
          ]
        }
        """;

    [Fact]
    public async Task SearchArtistsAsync_maps_every_artist_in_the_response()
    {
        var (client, _) = CreateClient(HttpStatusCode.OK, NirvanaSearchJson);

        var page = await client.SearchArtistsAsync("Nirvana", 25, 0, CancellationToken.None);

        Assert.Equal(2, page.Total);
        Assert.Equal(2, page.Artists.Count);
        var first = page.Artists[0];
        Assert.Equal(Guid.Parse("5b11f4ce-a62d-471e-81fc-a69a8278c7da"), first.Id);
        Assert.Equal("Nirvana", first.Name);
        Assert.Equal("90s US grunge band", first.Disambiguation);
        Assert.Equal("US", first.Country);
        Assert.Equal(100, first.Score);
    }

    [Fact]
    public async Task SearchArtistsAsync_sends_an_escaped_phrase_query_with_limit_offset_and_json_format()
    {
        var (client, handler) = CreateClient(HttpStatusCode.OK, """{ "count": 0, "offset": 0, "artists": [] }""");

        await client.SearchArtistsAsync("AC/DC", 10, 20, CancellationToken.None);

        // AbsoluteUri keeps the escaping exactly as sent; Uri.ToString() would unescape quotes.
        var uri = handler.LastRequest!.RequestUri!.AbsoluteUri;
        Assert.StartsWith("https://musicbrainz.test/ws/2/artist?query=", uri, StringComparison.Ordinal);
        Assert.Contains(Uri.EscapeDataString("artist:\"AC/DC\""), uri, StringComparison.Ordinal);
        Assert.Contains("&limit=10&offset=20&fmt=json", uri, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Nirvana", "artist:\"Nirvana\"")]
    [InlineData("  Nirvana  ", "artist:\"Nirvana\"")]
    [InlineData("The \"Band\"", "artist:\"The \\\"Band\\\"\"")]
    [InlineData(@"Back\slash", "artist:\"Back\\\\slash\"")]
    public void BuildArtistQuery_wraps_the_name_in_an_escaped_phrase(string name, string expected)
    {
        Assert.Equal(expected, MusicBrainzClient.BuildArtistQuery(name));
    }

    [Theory]
    [InlineData("nirv", "artist:(nirv*)")]
    [InlineData("  Red Hot Chil ", "artist:(red AND hot AND chil*)")]
    [InlineData("AC/DC", "artist:(ac AND dc*)")]
    [InlineData("Beyoncé", "artist:(beyonce*)")]
    [InlineData("a+b (c) \"d\" e*", "artist:(a AND b AND c AND d AND e*)")]
    [InlineData("Simon AND Garfunkel", "artist:(simon AND and AND garfunkel*)")]
    public void BuildSuggestionQuery_matches_every_word_with_the_last_as_a_prefix(string text, string expected)
    {
        Assert.Equal(expected, MusicBrainzClient.BuildSuggestionQuery(text));
    }

    [Fact]
    public void BuildSuggestionQuery_returns_null_when_there_is_nothing_searchable()
    {
        Assert.Null(MusicBrainzClient.BuildSuggestionQuery("?!-"));
    }

    [Fact]
    public async Task SuggestArtistsAsync_sends_a_low_priority_prefix_query()
    {
        var (client, handler) = CreateClient(HttpStatusCode.OK, NirvanaSearchJson);

        var matches = await client.SuggestArtistsAsync("Nirv", 5, CancellationToken.None);

        var request = handler.LastRequest!;
        Assert.Contains(Uri.EscapeDataString("artist:(nirv*)"), request.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
        Assert.Contains("&limit=5&offset=0&fmt=json", request.RequestUri.AbsoluteUri, StringComparison.Ordinal);
        Assert.True(request.Options.TryGetValue(RateLimitingHandler.SkipIfBusy, out var skipIfBusy) && skipIfBusy);
        Assert.NotEmpty(matches);
    }

    [Fact]
    public async Task SuggestArtistsAsync_does_not_call_MusicBrainz_for_punctuation_only()
    {
        var (client, handler) = CreateClient(HttpStatusCode.OK, NirvanaSearchJson);

        var matches = await client.SuggestArtistsAsync("?!-", 5, CancellationToken.None);

        Assert.Empty(matches);
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task SearchArtistsAsync_is_not_low_priority()
    {
        var (client, handler) = CreateClient(HttpStatusCode.OK, NirvanaSearchJson);

        await client.SearchArtistsAsync("Nirvana", 5, 0, CancellationToken.None);

        Assert.False(handler.LastRequest!.Options.TryGetValue(RateLimitingHandler.SkipIfBusy, out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task SearchArtistsAsync_throws_unavailable_when_MusicBrainz_returns_an_error(HttpStatusCode statusCode)
    {
        var (client, _) = CreateClient(statusCode);

        await Assert.ThrowsAsync<MusicBrainzUnavailableException>(
            () => client.SearchArtistsAsync("Nirvana", 25, 0, CancellationToken.None));
    }

    [Fact]
    public async Task SearchArtistsAsync_throws_unavailable_when_the_response_is_not_valid_json()
    {
        var (client, _) = CreateClient(HttpStatusCode.OK, "<html>maintenance</html>");

        await Assert.ThrowsAsync<MusicBrainzUnavailableException>(
            () => client.SearchArtistsAsync("Nirvana", 25, 0, CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task SearchArtistsAsync_rejects_a_limit_outside_1_to_100(int limit)
    {
        var (client, _) = CreateClient(HttpStatusCode.OK);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => client.SearchArtistsAsync("Nirvana", limit, 0, CancellationToken.None));
    }

    private static (MusicBrainzClient Client, StubHttpMessageHandler Handler) CreateClient(
        HttpStatusCode statusCode,
        string body = "")
    {
        var handler = new StubHttpMessageHandler(statusCode, body);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://musicbrainz.test/ws/2/") };
        return (new MusicBrainzClient(httpClient, NullLogger<MusicBrainzClient>.Instance), handler);
    }
}
