using Microsoft.AspNetCore.Diagnostics;
using MusicBrainz.Core.Abstractions;

namespace MusicBrainz.Api.ErrorHandling;

/// <summary>
/// Turns a MusicBrainz outage into a 503 Problem Details response with a Retry-After
/// header. Any other exception falls through to the default 500 handling.
/// </summary>
internal sealed partial class MusicBrainzUnavailableExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<MusicBrainzUnavailableExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not MusicBrainzUnavailableException)
        {
            return false;
        }

        LogUnavailable(logger, exception);

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = "5";

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Title = "The music catalogue is temporarily unavailable.",
                Detail = "MusicBrainz could not be reached. Please try again shortly.",
                Status = StatusCodes.Status503ServiceUnavailable,
            },
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "MusicBrainz is unavailable")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);
}
