namespace MusicBrainz.Core.Abstractions;

/// <summary>
/// Thrown when the MusicBrainz web service cannot be reached or returns an unexpected response.
/// The API turns this into a 503 response so callers know to retry later.
/// </summary>
public sealed class MusicBrainzUnavailableException : Exception
{
    public MusicBrainzUnavailableException()
    {
    }

    public MusicBrainzUnavailableException(string message)
        : base(message)
    {
    }

    public MusicBrainzUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
