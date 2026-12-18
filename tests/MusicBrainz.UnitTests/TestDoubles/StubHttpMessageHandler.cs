using System.Net;
using System.Text;

namespace MusicBrainz.UnitTests.TestDoubles;

/// <summary>Returns a fixed response and records the request it received.</summary>
internal sealed class StubHttpMessageHandler(HttpStatusCode statusCode, string body = "") : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        return Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
    }
}
