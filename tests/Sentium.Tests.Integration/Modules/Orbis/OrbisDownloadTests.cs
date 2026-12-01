using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Sentium.Core.Results;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Catalog;
using Sentium.Orbis.Features.Downloads;
using Sentium.Orbis.Features.Maintenance;
using Sentium.Tests.Integration.Modules.Identity;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Orbis;

/// <summary>
/// The catalog is refreshed from a local stand-in for Kiwix, a book is queued, resumed from a partial file over HTTP
/// ranges, verified against its SHA-256 and installed; a corrupted transfer is rejected and its partial file removed.
/// The download worker does not run in tests, so the runner is driven directly.
/// </summary>
public sealed class OrbisDownloadTests(OrbisWebApplicationFactory factory) : IClassFixture<OrbisWebApplicationFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Download_ResumesVerifiesAndInstallsTheBook()
    {
        using var client = factory.CreateClient();
        await RefreshCatalogAsync(client);

        var entry = await FindEntryAsync(client, "Catalog test");
        Assert.Equal(CatalogInstallState.NotInstalled, entry.Install);

        var queued = await QueueAsync(client, OrbisWebApplicationFactory.CatalogBookId);
        Assert.Equal(DownloadState.Queued, queued.State);

        // Half the file is already on disk from an interrupted earlier attempt.
        var half = factory.CatalogBookBytes.Length / 2;
        await File.WriteAllBytesAsync(PartPath(OrbisWebApplicationFactory.CatalogFileName), factory.CatalogBookBytes[..half], Ct);

        await RunAsync(queued.Id);

        var done = await GetDownloadAsync(client, queued.Id);
        Assert.Equal(DownloadState.Completed, done.State);
        Assert.Equal(factory.CatalogBookBytes.Length, done.DownloadedBytes);
        Assert.Contains($"bytes={half}-", factory.Stub.FileRanges, StringComparer.Ordinal);

        Assert.True(File.Exists(BookPath(OrbisWebApplicationFactory.CatalogFileName)));
        Assert.False(File.Exists(PartPath(OrbisWebApplicationFactory.CatalogFileName)));

        var books = (await client.GetFromJsonAsync<List<BookDto>>("/api/orbis/books", Ct))!;
        var book = Assert.Single(books, b => b.FileName == OrbisWebApplicationFactory.CatalogFileName);
        Assert.Equal(BookStatus.Active, book.Status);
        Assert.Equal(BookSource.Catalog, book.Source);

        Assert.Equal(CatalogInstallState.Installed, (await FindEntryAsync(client, "Catalog test")).Install);

        var again = await client.PostAsJsonAsync("/api/orbis/downloads", new QueueDownloadRequest(OrbisWebApplicationFactory.CatalogBookId), Ct);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Download_RejectsAFileThatDoesNotMatchItsChecksum()
    {
        using var client = factory.CreateClient();
        await RefreshCatalogAsync(client);

        var queued = await QueueAsync(client, OrbisWebApplicationFactory.CorruptBookId);
        await RunAsync(queued.Id);

        var failed = await GetDownloadAsync(client, queued.Id);
        Assert.Equal(DownloadState.Failed, failed.State);
        Assert.Contains("checksum", failed.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(PartPath(OrbisWebApplicationFactory.CorruptFileName)));
        Assert.False(File.Exists(BookPath(OrbisWebApplicationFactory.CorruptFileName)));

        var resumed = await client.PostAsync($"/api/orbis/downloads/{queued.Id}/resume", null, Ct);
        Assert.Equal(DownloadState.Queued, (await resumed.Content.ReadFromJsonAsync<BookDownloadDto>(Ct))!.State);

        var cancelled = await client.PostAsync($"/api/orbis/downloads/{queued.Id}/cancel", null, Ct);
        Assert.Equal(DownloadState.Cancelled, (await cancelled.Content.ReadFromJsonAsync<BookDownloadDto>(Ct))!.State);
    }

    [Fact]
    public async Task Updates_AreFoundOnlyWhenTheCatalogIsCheckedAndStartedByHand()
    {
        // An older build of the catalog's book is already on disk (copied in by hand).
        const string older = "test_en_catalog_nopic_2026-05.zim";
        await File.WriteAllBytesAsync(
            BookPath(older),
            OrbisWebApplicationFactory.BuildBook("test_en_catalog", "Catalog test", Guid.Parse("e1f2a3b4-c5d6-4e7f-8a9b-0c1d2e3f4a5b"), "2026-05-01"),
            Ct);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<LibraryScanner>().ScanAsync(Ct);
            await scope.ServiceProvider.GetRequiredService<BookIntegrityChecker>().VerifyPendingAsync(Ct);
        }

        using var client = factory.CreateClient();
        await RefreshCatalogAsync(client);

        var book = (await client.GetFromJsonAsync<List<BookDto>>("/api/orbis/books?all=true", Ct))!.Single(b => b.FileName == older);
        Assert.NotNull(book.Update);
        Assert.Equal(OrbisWebApplicationFactory.CatalogBookId, book.Update.CatalogEntryId);
        Assert.Equal(new DateOnly(2026, 11, 1), book.Update.Date);
        Assert.Null(book.Update.DownloadId);

        // Nothing was queued on its own: the update starts when a Sovereign asks.
        Assert.DoesNotContain((await client.GetFromJsonAsync<List<BookDownloadDto>>("/api/orbis/downloads", Ct))!, d => d.CatalogEntryId == OrbisWebApplicationFactory.CatalogBookId && d.State == DownloadState.Queued);

        var queued = await QueueAsync(client, book.Update.CatalogEntryId);
        Assert.True(queued.IsUpdate);

        var updating = (await client.GetFromJsonAsync<List<BookDto>>("/api/orbis/books?all=true", Ct))!.Single(b => b.FileName == older);
        Assert.Equal(queued.Id, updating.Update!.DownloadId);

        // Leave the library as the other tests expect it: no download, and no older build of the catalog's book.
        await client.PostAsync($"/api/orbis/downloads/{queued.Id}/cancel", null, Ct);
        (await client.DeleteAsync($"/api/orbis/books/{book.Id}", Ct)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task CatalogAndDownloads_AreForSovereignsOnly()
    {
        using var member = factory.CreateClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/orbis/catalog", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/orbis/downloads", Ct)).StatusCode);
    }

    private static async Task RefreshCatalogAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/orbis/catalog/refresh", null, Ct);
        response.EnsureSuccessStatusCode();
        var status = (await response.Content.ReadFromJsonAsync<CatalogStatusDto>(Ct))!;
        Assert.Null(status.LastError);
        Assert.Equal(2, status.EntryCount);
    }

    private static async Task<CatalogEntryDto> FindEntryAsync(HttpClient client, string title)
    {
        var page = (await client.GetFromJsonAsync<PagedResponse<CatalogEntryDto>>($"/api/orbis/catalog?q={Uri.EscapeDataString(title)}", Ct))!;
        return Assert.Single(page.Items);
    }

    private static async Task<BookDownloadDto> QueueAsync(HttpClient client, Guid catalogEntryId)
    {
        var response = await client.PostAsJsonAsync("/api/orbis/downloads", new QueueDownloadRequest(catalogEntryId), Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BookDownloadDto>(Ct))!;
    }

    private static async Task<BookDownloadDto> GetDownloadAsync(HttpClient client, Guid id)
    {
        var downloads = (await client.GetFromJsonAsync<List<BookDownloadDto>>("/api/orbis/downloads", Ct))!;
        return Assert.Single(downloads, d => d.Id == id);
    }

    private async Task RunAsync(Guid downloadId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DownloadRunner>().RunAsync(downloadId, Ct);
    }

    private string BookPath(string fileName) => Path.Combine(factory.LibraryPath, "books", fileName);

    private string PartPath(string fileName) => BookPath(fileName) + ".part";
}
