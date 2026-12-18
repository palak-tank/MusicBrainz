using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MusicBrainz.Api.IntegrationTests.TestDoubles;
using MusicBrainz.Core.Abstractions;

namespace MusicBrainz.Api.IntegrationTests;

/// <summary>Hosts the API in memory with the MusicBrainz client replaced by a fake.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    internal FakeMusicBrainzClient MusicBrainz { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IMusicBrainzClient>();
            services.AddSingleton<IMusicBrainzClient>(MusicBrainz);
        });
    }
}
