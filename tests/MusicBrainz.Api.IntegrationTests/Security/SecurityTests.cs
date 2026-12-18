using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace MusicBrainz.Api.IntegrationTests.Security;

public sealed class SecurityTests
{
    [Fact]
    public async Task Returns_429_with_retry_after_once_a_client_exceeds_its_limit()
    {
        using var factory = new ApiFactory();
        using var limited = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RateLimiting:PermitLimit"] = "2",
                    ["RateLimiting:WindowSeconds"] = "60",
                })));
        using var client = limited.CreateClient();
        var url = new Uri("/api/v1/artists/search?name=Nirvana", UriKind.Relative);

        using var first = await client.GetAsync(url);
        using var second = await client.GetAsync(url);
        using var third = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.True(third.Headers.Contains("Retry-After"));
        Assert.Equal("application/problem+json", third.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Health_checks_are_not_rate_limited()
    {
        using var factory = new ApiFactory();
        using var limited = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["RateLimiting:PermitLimit"] = "1" })));
        using var client = limited.CreateClient();
        var url = new Uri("/health/live", UriKind.Relative);

        for (var i = 0; i < 3; i++)
        {
            using var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/api/v1/artists/search")]
    public async Task Responses_include_security_headers(string path)
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative));

        AssertSecurityHeaders(response);
    }

    [Fact]
    public async Task Error_responses_from_the_exception_handler_include_security_headers()
    {
        using var factory = new ApiFactory();
        factory.MusicBrainz.IsUnavailable = true;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/v1/artists/search?name=Nirvana", UriKind.Relative));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        AssertSecurityHeaders(response);
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", Header(response, "Content-Security-Policy"));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? values.Single() : null;
}
