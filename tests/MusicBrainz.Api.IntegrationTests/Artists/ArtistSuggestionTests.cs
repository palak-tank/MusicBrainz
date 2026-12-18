using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using MusicBrainz.Api.Artists;
using MusicBrainz.Core.Artists;

namespace MusicBrainz.Api.IntegrationTests.Artists;

public sealed class ArtistSuggestionTests
{
    private static ArtistMatch[] SixArtists() =>
        Enumerable.Range(1, 6)
            .Select(i => new ArtistMatch(Guid.NewGuid(), $"Nirvana {i}", $"Nirvana {i}", null, "Group", "US", 100 - i))
            .ToArray();

    [Fact]
    public async Task Returns_up_to_five_suggestions()
    {
        using var factory = new ApiFactory();
        factory.MusicBrainz.Artists = SixArtists();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(" Nirv "));
        var body = await response.Content.ReadFromJsonAsync<ArtistSuggestionsResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Nirv", body!.Query);
        Assert.Equal(5, body.Artists.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ni")]
    [InlineData("  ni  ")]
    public async Task Returns_400_for_fewer_than_three_characters(string name)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(name));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, factory.MusicBrainz.SuggestionCalls);
    }

    [Fact]
    public async Task Answers_repeated_prefixes_from_the_cache_ignoring_case_and_spacing()
    {
        using var factory = new ApiFactory();
        factory.MusicBrainz.Artists = SixArtists();
        using var client = factory.CreateClient();

        foreach (var name in new[] { "red hot", "Red Hot", "  RED   hot " })
        {
            using var response = await client.GetAsync(Url(name));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        Assert.Equal(1, factory.MusicBrainz.SuggestionCalls);
    }

    [Fact]
    public async Task Returns_503_and_does_not_cache_when_MusicBrainz_is_unavailable()
    {
        using var factory = new ApiFactory();
        factory.MusicBrainz.IsUnavailable = true;
        using var client = factory.CreateClient();

        using var failed = await client.GetAsync(Url("Nirv"));
        factory.MusicBrainz.IsUnavailable = false;
        using var retried = await client.GetAsync(Url("Nirv"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.True(failed.Headers.Contains("Retry-After"));
        Assert.Equal("application/problem+json", failed.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal(2, factory.MusicBrainz.SuggestionCalls);
    }

    [Fact]
    public async Task Suggestions_and_searches_have_separate_rate_limits()
    {
        using var factory = new ApiFactory();
        using var limited = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:PermitLimit"] = "1",
                    ["RateLimiting:SuggestionPermitLimit"] = "2",
                    ["RateLimiting:WindowSeconds"] = "60",
                })));
        using var client = limited.CreateClient();
        var search = new Uri("/api/v1/artists/search?name=Nirvana", UriKind.Relative);

        using var firstSearch = await client.GetAsync(search);
        using var secondSearch = await client.GetAsync(search);
        using var firstSuggestion = await client.GetAsync(Url("Nirv"));
        using var secondSuggestion = await client.GetAsync(Url("Nirva"));
        using var thirdSuggestion = await client.GetAsync(Url("Nirvan"));

        Assert.Equal(HttpStatusCode.OK, firstSearch.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, secondSearch.StatusCode);
        Assert.Equal(HttpStatusCode.OK, firstSuggestion.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondSuggestion.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, thirdSuggestion.StatusCode);
    }

    private static Uri Url(string name) =>
        new($"/api/v1/artists/suggestions?name={Uri.EscapeDataString(name)}", UriKind.Relative);
}
