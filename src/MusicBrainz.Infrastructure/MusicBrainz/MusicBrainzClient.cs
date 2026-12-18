using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.Logging;
using MusicBrainz.Core.Abstractions;
using MusicBrainz.Core.Artists;
using MusicBrainz.Infrastructure.MusicBrainz.Contracts;

namespace MusicBrainz.Infrastructure.MusicBrainz;

/// <summary>
/// Typed HTTP client for the MusicBrainz web service (version 2, JSON).
/// Rate limiting, retries and timeouts are added by the HTTP pipeline, not here.
/// </summary>
internal sealed partial class MusicBrainzClient(HttpClient httpClient, ILogger<MusicBrainzClient> logger)
    : IMusicBrainzClient
{
    public Task<ArtistSearchPage> SearchArtistsAsync(
        string name,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 100);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);

        return QueryArtistsAsync(BuildArtistQuery(name), limit, offset, lowPriority: false, cancellationToken);
    }

    public async Task<IReadOnlyList<ArtistMatch>> SuggestArtistsAsync(
        string text,
        int limit,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, 100);

        var query = BuildSuggestionQuery(text);
        if (query is null)
        {
            // Nothing searchable (e.g. only punctuation), so don't spend a request on it.
            return [];
        }

        var page = await QueryArtistsAsync(query, limit, offset: 0, lowPriority: true, cancellationToken)
            .ConfigureAwait(false);
        return page.Artists;
    }

    private async Task<ArtistSearchPage> QueryArtistsAsync(
        string luceneQuery,
        int limit,
        int offset,
        bool lowPriority,
        CancellationToken cancellationToken)
    {
        var requestUri = string.Create(
            CultureInfo.InvariantCulture,
            $"artist?query={Uri.EscapeDataString(luceneQuery)}&limit={limit}&offset={offset}&fmt=json");

        var response = await GetAsync<ArtistSearchResponse>(requestUri, lowPriority, cancellationToken)
            .ConfigureAwait(false);

        var artists = response.Artists?
            .Select(a => new ArtistMatch(a.Id, a.Name, a.SortName, a.Disambiguation, a.Type, a.Country, a.Score))
            .ToList() ?? [];

        return new ArtistSearchPage(artists, response.Count);
    }

    /// <summary>
    /// Builds a Lucene query that searches the artist name and its aliases as a phrase,
    /// escaping characters that have a meaning in Lucene syntax.
    /// </summary>
    internal static string BuildArtistQuery(string name)
    {
        var escaped = new StringBuilder(name.Length + 8);
        foreach (var c in name.Trim())
        {
            if (c is '\\' or '"')
            {
                escaped.Append('\\');
            }

            escaped.Append(c);
        }

        return $"artist:\"{escaped}\"";
    }

    /// <summary>
    /// Builds a Lucene query that matches artist names containing every typed word, with
    /// the last word as a prefix: "red hot chil" becomes <c>artist:(red AND hot AND chil*)</c>.
    /// Returns null when the text has no letters or digits.
    /// </summary>
    /// <remarks>
    /// Text is split on anything that is not a letter or digit, which mirrors how
    /// MusicBrainz splits names into words ("AC/DC" is indexed as "ac" and "dc"), and
    /// leaves no Lucene syntax to escape. Wildcard terms are not normalised by the
    /// search engine, so they are lower-cased and accents are removed here to match
    /// the index.
    /// </remarks>
    internal static string? BuildSuggestionQuery(string text)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
            {
                word.Append(char.ToLowerInvariant(c));
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }

        if (word.Length > 0)
        {
            words.Add(word.ToString());
        }

        if (words.Count == 0)
        {
            return null;
        }

        words[^1] += "*";
        return $"artist:({string.Join(" AND ", words)})";
    }

    private async Task<T> GetAsync<T>(string requestUri, bool lowPriority, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            if (lowPriority)
            {
                request.Options.Set(RateLimitingHandler.SkipIfBusy, true);
            }

            using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                LogUnexpectedStatus(logger, (int)response.StatusCode, requestUri);
                throw new MusicBrainzUnavailableException(
                    $"MusicBrainz returned HTTP {(int)response.StatusCode}.");
            }

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken).ConfigureAwait(false)
                ?? throw new MusicBrainzUnavailableException("MusicBrainz returned an empty response.");
        }
        catch (HttpRequestException ex)
        {
            throw new MusicBrainzUnavailableException("MusicBrainz could not be reached.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A timeout from the resilience pipeline, not the caller cancelling.
            throw new MusicBrainzUnavailableException("MusicBrainz did not respond in time.", ex);
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new MusicBrainzUnavailableException("MusicBrainz returned a response that could not be read.", ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "MusicBrainz returned HTTP {StatusCode} for {RequestUri}")]
    private static partial void LogUnexpectedStatus(ILogger logger, int statusCode, string requestUri);
}
