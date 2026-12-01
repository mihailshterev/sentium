using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sentium.Core.Constants;
using Sentium.Orbis.Contracts;
using Sentium.Orbis.Features.Books;
using Sentium.Registry.Contracts;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Orbis;

/// <summary>
/// A Sovereign switches the library off in Settings: every library endpoint but the status answers "switched off", the
/// assistants' tools are withdrawn, and switching it back on restores everything with the books untouched.
/// </summary>
public sealed class OrbisSwitchTests(OrbisWebApplicationFactory factory) : IClassFixture<OrbisWebApplicationFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SwitchingOff_BlocksTheLibraryUntilSwitchedBackOn()
    {
        using var client = factory.CreateClient();
        var library = factory.Services.GetRequiredService<ILibraryAgentAccess>();

        await SetEnabledAsync(false);
        try
        {
            var status = (await client.GetFromJsonAsync<LibraryStatusDto>("/api/orbis/status", Ct))!;
            Assert.True(status.Configured);
            Assert.False(status.Enabled);

            foreach (var url in new[] { "/api/orbis/books", "/api/orbis/search?q=water", "/api/orbis/maps", "/api/orbis/catalog", "/api/orbis/downloads" })
            {
                Assert.Equal(HttpStatusCode.Conflict, (await client.GetAsync(url, Ct)).StatusCode);
            }

            Assert.False(await library.IsEnabledAsync(Ct));
            Assert.True(File.Exists(Path.Combine(factory.LibraryPath, "books", OrbisWebApplicationFactory.BookFileName)));
        }
        finally
        {
            await SetEnabledAsync(true);
        }

        Assert.True((await client.GetFromJsonAsync<LibraryStatusDto>("/api/orbis/status", Ct))!.Enabled);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/orbis/books", Ct)).StatusCode);
        Assert.True(await library.IsEnabledAsync(Ct));
    }

    private async Task SetEnabledAsync(bool enabled)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ISettingsService>()
            .UpdateAsync(SettingsKeys.Library, null, JsonSerializer.SerializeToElement(new { enabled }), "test", Ct);
    }
}
