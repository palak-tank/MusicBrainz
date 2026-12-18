using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Hybrid;
using MusicBrainz.Api.Security;
using MusicBrainz.Core.Abstractions;

namespace MusicBrainz.Api.Artists;

public static class ArtistEndpoints
{
    public const int MaxNameLength = 200;
    public const int DefaultLimit = 25;
    public const int MaxLimit = 100;
    public const int MinSuggestionLength = 3;
    public const int SuggestionLimit = 5;

    private static readonly HybridCacheEntryOptions SuggestionCacheOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(10),
        LocalCacheExpiration = TimeSpan.FromMinutes(10),
    };

    public static IEndpointRouteBuilder MapArtistEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/artists")
            .WithTags("Artists")
            .RequireRateLimiting(SecurityExtensions.PerClientPolicy);

        group.MapGet("/search", SearchAsync)
            .WithName("SearchArtists")
            .WithSummary("Search MusicBrainz for artists by name.")
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesProblem(StatusCodes.Status504GatewayTimeout);

        // Suggestions have their own per-client limit; endpoint metadata overrides the group's.
        group.MapGet("/suggestions", SuggestAsync)
            .WithName("SuggestArtists")
            .WithSummary("Suggest artists whose names start with the typed text, for search-as-you-type.")
            .RequireRateLimiting(SecurityExtensions.SuggestionsPerClientPolicy)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        // TODO: once Coles answers the clarifying questions, decide here whether a
        // single match returns that artist's releases instead of the list of matches.

        return app;
    }

    private static async Task<Results<Ok<ArtistSearchResponse>, ValidationProblem>> SearchAsync(
        string? name,
        int? limit,
        int? offset,
        IMusicBrainzClient client,
        CancellationToken cancellationToken)
    {
        var errors = Validate(name, limit);
        if (offset < 0)
        {
            errors["offset"] = ["The offset must be 0 or more."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var query = name!.Trim();
        var pageSize = limit ?? DefaultLimit;
        var skip = offset ?? 0;
        var page = await client.SearchArtistsAsync(query, pageSize, skip, cancellationToken);

        return TypedResults.Ok(new ArtistSearchResponse(
            query,
            page.Artists.Select(ArtistResponse.From).ToList(),
            page.Total,
            skip,
            pageSize));
    }

    private static async Task<Results<Ok<ArtistSuggestionsResponse>, ValidationProblem, ProblemHttpResult>> SuggestAsync(
        string? name,
        IMusicBrainzClient client,
        HybridCache cache,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var errors = Validate(name, limit: null);
        if (errors.Count == 0 && name!.Trim().Length < MinSuggestionLength)
        {
            errors["name"] = [$"Type at least {MinSuggestionLength} characters to get suggestions."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var query = name!.Trim();

        // "Nirv", "nirv " and "NIRV" share one cache entry. Popular prefixes are then
        // answered without touching MusicBrainz, and concurrent requests for the same
        // prefix share one call. Failures are not cached.
        var cacheKey = "artist-suggestions:" + string.Join(' ', query.ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        try
        {
            var suggestions = await cache.GetOrCreateAsync(
                cacheKey,
                (client, query),
                static async (state, ct) =>
                    (await state.client.SuggestArtistsAsync(state.query, SuggestionLimit, ct).ConfigureAwait(false))
                        .Select(ArtistResponse.From)
                        .ToList(),
                SuggestionCacheOptions,
                cancellationToken: cancellationToken);

            return TypedResults.Ok(new ArtistSuggestionsResponse(query, suggestions));
        }
        catch (MusicBrainzUnavailableException)
        {
            // Usually just "busy": suggestions never wait for a MusicBrainz slot. Handled
            // here rather than by the global handler so it isn't logged as an outage.
            httpContext.Response.Headers.RetryAfter = "1";
            return TypedResults.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Suggestions are temporarily unavailable.",
                detail: "Search still works. Please keep typing or press Search.");
        }
    }

    private static Dictionary<string, string[]> Validate(string? name, int? limit)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["An artist or band name is required."];
        }
        else if (name.Trim().Length > MaxNameLength)
        {
            errors["name"] = [$"The name must be {MaxNameLength} characters or fewer."];
        }

        if (limit is < 1 or > MaxLimit)
        {
            errors["limit"] = [$"The limit must be between 1 and {MaxLimit}."];
        }

        return errors;
    }
}
