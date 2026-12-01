using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Sentium.Tests.Integration.Modules.Orbis;

/// <summary>
/// A local stand-in for the Kiwix catalog and a download mirror, over plain HTTP on loopback: an OPDS feed listing the
/// given books, a metalink for each, and the files themselves with range support. Records the Range header of every
/// file request, so a test can see a download resume.
/// </summary>
public sealed class KiwixDownloadStub : IAsyncDisposable
{
    private readonly Dictionary<string, StubBook> books = new(StringComparer.Ordinal);
    private WebApplication? app;

    public ConcurrentQueue<string?> FileRanges { get; } = new();

    public Uri BaseAddress { get; private set; } = new("http://127.0.0.1/");

    public Uri CatalogUrl => new(BaseAddress, "catalog/v2/");

    /// <param name="servedBytes">What the mirror sends; differs from <paramref name="bytes"/> to simulate corruption.</param>
    public void AddBook(Guid id, string fileName, string name, string title, DateOnly date, byte[] bytes, byte[]? servedBytes = null)
    {
        books[fileName] = new StubBook(id, fileName, name, title, date, bytes, servedBytes ?? bytes);
    }

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        app = builder.Build();

        app.MapGet("/catalog/v2/entries", () => Results.Text(Feed(), "application/atom+xml"));
        app.MapGet("/files/{file}", (string file, HttpRequest request) =>
        {
            if (file.EndsWith(".meta4", StringComparison.Ordinal) && books.TryGetValue(file[..^".meta4".Length], out var described))
            {
                return Results.Text(Metalink(described), "application/metalink4+xml");
            }

            if (!books.TryGetValue(file, out var book))
            {
                return Results.NotFound();
            }

            FileRanges.Enqueue(request.Headers.Range.ToString() is { Length: > 0 } range ? range : null);
            return Results.File(book.Served, "application/octet-stream", enableRangeProcessing: true);
        });

        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        BaseAddress = new Uri(address.EndsWith('/') ? address : address + "/");
    }

    public async ValueTask DisposeAsync()
    {
        if (app is not null)
        {
            await app.DisposeAsync();
        }
    }

    private string Feed()
    {
        var entries = string.Concat(books.Values.Select(b =>
            $"""
              <entry>
                <id>urn:uuid:{b.Id}</id>
                <title>{b.Title}</title>
                <summary>Stub book</summary>
                <language>eng</language>
                <name>{b.Name}</name>
                <flavour>nopic</flavour>
                <category>test</category>
                <tags>_ftindex:no</tags>
                <articleCount>2</articleCount>
                <mediaCount>0</mediaCount>
                <dc:issued>{b.Date:yyyy-MM-dd}T00:00:00Z</dc:issued>
                <link rel="http://opds-spec.org/acquisition/open-access" type="application/x-zim" href="{new Uri(BaseAddress, $"files/{b.FileName}.meta4")}" length="{b.Bytes.Length}" />
              </entry>
            """));

        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <feed xmlns="http://www.w3.org/2005/Atom" xmlns:dc="http://purl.org/dc/terms/">
              <id>stub</id>
            {entries}
            </feed>
            """;
    }

    private string Metalink(StubBook book) =>
        $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <metalink xmlns="urn:ietf:params:xml:ns:metalink">
          <file name="{book.FileName}">
            <size>{book.Bytes.Length}</size>
            <hash type="sha-256">{Convert.ToHexStringLower(SHA256.HashData(book.Bytes))}</hash>
            <url priority="1">{new Uri(BaseAddress, $"files/{book.FileName}")}</url>
          </file>
        </metalink>
        """;

    private sealed record StubBook(Guid Id, string FileName, string Name, string Title, DateOnly Date, byte[] Bytes, byte[] Served);
}
