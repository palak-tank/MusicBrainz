using System.Net;
using System.Net.Http.Json;
using MusicBrainz.Api.Artists;
using MusicBrainz.Core.Artists;

namespace MusicBrainz.Api.IntegrationTests.Artists;

public sealed class ArtistSearchTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Returns_matching_artists()
    {
        factory.MusicBrainz.IsUnavailable = false;
        factory.MusicBrainz.Artists =
        [
            new ArtistMatch(Guid.NewGuid(), "Nirvana", "Nirvana", "90s US grunge band", "Group", "US", 100),
            new ArtistMatch(Guid.NewGuid(), "Nirvana", "Nirvana", "60s band from the UK", "Group", "GB", 100),
        ];

        var response = await _client.GetAsync(new Uri("/api/v1/artists/search?name=Nirvana", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ArtistSearchResponse>();
        Assert.NotNull(body);
        Assert.Equal("Nirvana", body.Query);
        Assert.Equal(2, body.Artists.Count);
    }

    [Fact]
    public async Task Returns_the_requested_page_with_the_total()
    {
        factory.MusicBrainz.IsUnavailable = false;
        factory.MusicBrainz.Artists = Enumerable.Range(1, 23)
            .Select(i => new ArtistMatch(Guid.NewGuid(), $"Artist {i}", $"Artist {i}", null, "Person", null, 100))
            .ToArray();

        var response = await _client.GetAsync(
            new Uri("/api/v1/artists/search?name=Artist&limit=10&offset=20", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ArtistSearchResponse>();
        Assert.NotNull(body);
        Assert.Equal(23, body.Total);
        Assert.Equal(20, body.Offset);
        Assert.Equal(10, body.Limit);
        Assert.Equal(["Artist 21", "Artist 22", "Artist 23"], body.Artists.Select(a => a.Name));
    }

    [Fact]
    public async Task Defaults_to_the_first_page_of_25()
    {
        factory.MusicBrainz.IsUnavailable = false;
        factory.MusicBrainz.Artists = Enumerable.Range(1, 30)
            .Select(i => new ArtistMatch(Guid.NewGuid(), $"Artist {i}", $"Artist {i}", null, "Person", null, 100))
            .ToArray();

        var body = await _client.GetFromJsonAsync<ArtistSearchResponse>(
            new Uri("/api/v1/artists/search?name=Artist", UriKind.Relative));

        Assert.NotNull(body);
        Assert.Equal(0, body.Offset);
        Assert.Equal(ArtistEndpoints.DefaultLimit, body.Limit);
        Assert.Equal(ArtistEndpoints.DefaultLimit, body.Artists.Count);
        Assert.Equal(30, body.Total);
    }

    [Theory]
    [InlineData("/api/v1/artists/search")]
    [InlineData("/api/v1/artists/search?name=%20%20")]
    [InlineData("/api/v1/artists/search?name=Nirvana&limit=0")]
    [InlineData("/api/v1/artists/search?name=Nirvana&limit=101")]
    [InlineData("/api/v1/artists/search?name=Nirvana&offset=-1")]
    public async Task Returns_400_problem_details_for_invalid_input(string url)
    {
        var response = await _client.GetAsync(new Uri(url, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Returns_400_when_the_name_is_too_long()
    {
        var name = new string('a', ArtistEndpoints.MaxNameLength + 1);

        var response = await _client.GetAsync(new Uri($"/api/v1/artists/search?name={name}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Returns_503_with_retry_after_when_MusicBrainz_is_unavailable()
    {
        factory.MusicBrainz.IsUnavailable = true;
        try
        {
            var response = await _client.GetAsync(new Uri("/api/v1/artists/search?name=Nirvana", UriKind.Relative));

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.True(response.Headers.Contains("Retry-After"));
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
        finally
        {
            factory.MusicBrainz.IsUnavailable = false;
        }
    }

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var response = await _client.GetAsync(new Uri("/health/live", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
