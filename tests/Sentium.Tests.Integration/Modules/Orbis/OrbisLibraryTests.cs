using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Sentium.Orbis.Contracts;
using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Maintenance;
using Sentium.Tests.Integration.Modules.Identity;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Orbis;

/// <summary>
/// A book dropped into the library folder is found by the scan, written to the manifest, served by the real kiwix-serve
/// through the signed-in reader proxy (with scripts sandboxed off), and readable as text by assistants.
/// </summary>
public sealed class OrbisLibraryTests(OrbisWebApplicationFactory factory) : IClassFixture<OrbisWebApplicationFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Scan_RegistersTheBookAndKiwixServesItThroughTheProxy()
    {
        var result = await ScanAsync();
        Assert.Equal(1, result.Active);

        Assert.Contains(OrbisWebApplicationFactory.BookFileName, await File.ReadAllTextAsync(Path.Combine(factory.LibraryPath, "library.xml"), Ct), StringComparison.Ordinal);

        using var client = factory.CreateClient();
        var book = Assert.Single((await client.GetFromJsonAsync<List<BookDto>>("/api/orbis/books", Ct))!);
        Assert.Equal(OrbisWebApplicationFactory.BookSlug, book.Slug);
        Assert.Equal("Survival test", book.Title);
        Assert.Equal(BookStatus.Active, book.Status);
        Assert.Equal(2, book.ArticleCount);

        using var page = await WaitForArticleAsync(client, $"/api/orbis/kiwix/content/{OrbisWebApplicationFactory.BookSlug}/Water_purification");
        Assert.Contains("Boil for one minute.", await page.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

        var policy = string.Join(' ', page.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("sandbox allow-same-origin;", policy, StringComparison.Ordinal);
        Assert.Contains("script-src 'none'", policy, StringComparison.Ordinal);

        var status = (await client.GetFromJsonAsync<LibraryStatusDto>("/api/orbis/status", Ct))!;
        Assert.True(status.Configured);
        Assert.True(status.ServerReachable);
        Assert.Equal(1, status.ActiveBooks);
    }

    [Fact]
    public async Task Proxy_PassesRedirectsOnAndForwardsOnlyTheReaderPaths()
    {
        await ScanAsync();
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        using (await WaitForArticleAsync(client, $"/api/orbis/kiwix/content/{OrbisWebApplicationFactory.BookSlug}/Sofia"))
        {
        }

        using var redirect = await client.GetAsync($"/api/orbis/kiwix/content/{OrbisWebApplicationFactory.BookSlug}/Boiling_water", Ct);
        Assert.Equal(HttpStatusCode.Found, redirect.StatusCode);
        Assert.EndsWith("/Water_purification", redirect.Headers.Location?.ToString(), StringComparison.Ordinal);

        using var viewer = await client.GetAsync("/api/orbis/kiwix/viewer", Ct);
        Assert.Equal(HttpStatusCode.NotFound, viewer.StatusCode);
    }

    [Fact]
    public async Task AgentAccess_ReadsArticlesAndSectionsStraightFromTheArchive()
    {
        await ScanAsync();
        var library = factory.Services.GetRequiredService<ILibraryAgentAccess>();

        var overview = await library.GetOverviewAsync(Ct);
        Assert.Equal(OrbisWebApplicationFactory.BookSlug, Assert.Single(overview.Books).Slug);

        var whole = await library.ReadAsync(new LibraryReadRequest("Water purification", null, null, 5000), Ct);
        Assert.NotNull(whole);
        Assert.Equal("Water_purification", whole.Article);
        Assert.Equal("Boiling water kills most pathogens.\n\n## Boiling\nBoil for one minute.", whole.Text);
        Assert.Equal($"/orbis/read/{OrbisWebApplicationFactory.BookSlug}/Water_purification", whole.Link);

        var section = await library.ReadAsync(new LibraryReadRequest("Boiling_water", OrbisWebApplicationFactory.BookSlug, "boiling", 5000), Ct);
        Assert.NotNull(section);
        Assert.Equal("Water_purification", section.Article);
        Assert.Equal("## Boiling\nBoil for one minute.", section.Text);

        Assert.Null(await library.ReadAsync(new LibraryReadRequest("No such article", null, null, 5000), Ct));
    }

    [Fact]
    public async Task HandCopiedBook_IsNotServedWhenItsChecksumFails()
    {
        await ScanAsync();

        // A readable archive whose content no longer matches its built-in MD5 (here the stored checksum is altered).
        const string tampered = "test_en_tampered_2026-10.zim";
        var bytes = OrbisWebApplicationFactory.BuildSurvivalBook(Guid.Parse("c3b9e7a1-2d4f-4e6a-9b8c-1d2e3f4a5b6c"), "2026-10-01");
        bytes[^1] ^= 0x01;
        await File.WriteAllBytesAsync(Path.Combine(factory.LibraryPath, "books", tampered), bytes, Ct);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<LibraryScanner>().ScanAsync(Ct);
        }

        using var client = factory.CreateClient();
        var waiting = (await client.GetFromJsonAsync<List<BookDto>>("/api/orbis/books?all=true", Ct))!.Single(b => b.FileName == tampered);
        Assert.Equal(BookStatus.Verifying, waiting.Status);

        await ScanAsync();

        var rejected = (await client.GetFromJsonAsync<List<BookDto>>("/api/orbis/books?all=true", Ct))!.Single(b => b.FileName == tampered);
        Assert.Equal(BookStatus.Corrupt, rejected.Status);
        Assert.DoesNotContain(tampered, await File.ReadAllTextAsync(Path.Combine(factory.LibraryPath, "library.xml"), Ct), StringComparison.Ordinal);

        File.Delete(Path.Combine(factory.LibraryPath, "books", tampered));
        await ScanAsync();
    }

    [Fact]
    public async Task Delete_RemovesTheFileAndKeepsItFromComingBack()
    {
        const string older = "test_en_survival_2026-01.zim";
        var path = Path.Combine(factory.LibraryPath, "books", older);
        await File.WriteAllBytesAsync(path, OrbisWebApplicationFactory.BuildSurvivalBook(Guid.Parse("d4e5f6a7-b8c9-4d0e-9f1a-2b3c4d5e6f70"), "2026-01-01"), Ct);
        await ScanAsync();

        using var sovereign = factory.CreateClient();
        using var member = factory.CreateClientFor(Guid.NewGuid());
        var book = (await sovereign.GetFromJsonAsync<List<BookDto>>("/api/orbis/books?all=true", Ct))!.Single(b => b.FileName == older);
        Assert.Equal(BookStatus.Superseded, book.Status);

        Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync($"/api/orbis/books/{book.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await sovereign.DeleteAsync($"/api/orbis/books/{book.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sovereign.DeleteAsync($"/api/orbis/books/{book.Id}", Ct)).StatusCode);

        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFiles(Path.Combine(factory.LibraryPath, "books"), "*.removing"));

        await ScanAsync();
        var books = (await sovereign.GetFromJsonAsync<List<BookDto>>("/api/orbis/books?all=true", Ct))!;
        Assert.DoesNotContain(books, b => b.FileName == older);
        Assert.Contains(books, b => b.FileName == OrbisWebApplicationFactory.BookFileName && b.Status == BookStatus.Active);
    }

    [Fact]
    public async Task Rescan_IsForSovereignsOnly()
    {
        using var sovereign = factory.CreateClient();
        using var member = factory.CreateClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Accepted, (await sovereign.PostAsync("/api/orbis/books/rescan", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsync("/api/orbis/books/rescan", null, Ct)).StatusCode);
    }

    /// <summary>
    /// What the scan worker does: scan, then verify books that arrived by hand so they are served.
    /// </summary>
    private async Task<LibraryScanResult> ScanAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var scanner = scope.ServiceProvider.GetRequiredService<LibraryScanner>();
        await scanner.ScanAsync(Ct);
        await scope.ServiceProvider.GetRequiredService<BookIntegrityChecker>().VerifyPendingAsync(Ct);
        return await scanner.ScanAsync(Ct);
    }

    /// <summary>
    /// kiwix reloads the manifest on its own schedule after the scan rewrote it.
    /// </summary>
    private static async Task<HttpResponseMessage> WaitForArticleAsync(HttpClient client, string url)
    {
        for (var attempt = 0; ; attempt++)
        {
            var response = await client.GetAsync(url, Ct);
            if (response.IsSuccessStatusCode || attempt == 60)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                return response;
            }

            response.Dispose();
            await Task.Delay(TimeSpan.FromMilliseconds(500), Ct);
        }
    }
}
