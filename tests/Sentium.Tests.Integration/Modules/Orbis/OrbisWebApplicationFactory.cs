using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sentium.Codex.Contracts;
using Sentium.Tests.Integration.Common;
using Sentium.Tests.Unit.Modules.Orbis;

namespace Sentium.Tests.Integration.Modules.Orbis;

/// <summary>
/// The monolith with a real kiwix-serve (same pinned image as Compose) reading a temporary library that holds one
/// generated ZIM. kiwix exits without its manifest, so an empty one is written before it starts; the tests then run
/// the scanner, which rewrites it, and kiwix reloads it.
/// </summary>
public sealed class OrbisWebApplicationFactory : MonolithWebApplicationFactory
{
    public const string BookFileName = "test_en_survival_2026-10.zim";
    public const string BookSlug = "test_en_survival";
    public const string CatalogFileName = "test_en_catalog_nopic_2026-11.zim";
    public const string CorruptFileName = "test_en_damaged_nopic_2026-11.zim";
    public const string UpdateFileName = "test_en_update_nopic_2026-11.zim";

    public static readonly Guid CatalogBookId = Guid.Parse("0b9a3c51-1e7e-4d6a-9a43-6c1f0f5f2a11");
    public static readonly Guid CorruptBookId = Guid.Parse("7f3c2a10-5b8d-4e2f-8c61-2d9e4b7a6c33");

    /// <summary>
    /// The update test's own book, which no other test installs: its outcome must not depend on test order.
    /// </summary>
    public static readonly Guid UpdateBookId = Guid.Parse("3d6e8f20-9a1b-4c5d-8e7f-a1b2c3d4e5f6");

    private const string KiwixImage = "ghcr.io/kiwix/kiwix-serve:3.8.2@sha256:e478554a9920412eeb5ce1d73f24e4b28445ebed233187cdd03c623c32be46a5";
    private const string KiwixRoot = "/api/orbis/kiwix";
    private const ushort KiwixPort = 8080;

    private readonly string library = Directory.CreateTempSubdirectory("orbis-library-").FullName;
    private readonly IContainer kiwix;
    private readonly KiwixDownloadStub stub = new();

    public OrbisWebApplicationFactory()
    {
        Directory.CreateDirectory(Path.Combine(library, "books"));
        File.WriteAllText(Path.Combine(library, "library.xml"), "<library version=\"20110515\" />\n");
        File.WriteAllBytes(Path.Combine(library, "books", BookFileName), BuildSurvivalBook());

        kiwix = new ContainerBuilder(KiwixImage)
            .WithBindMount(library, "/orbis", AccessMode.ReadOnly)
            .WithPortBinding(KiwixPort, assignRandomHostPort: true)
            .WithCommand("--library", "/orbis/library.xml", "--monitorLibrary", "--nodatealiases", "--blockexternal", "--urlRootLocation", KiwixRoot)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(KiwixPort).ForPath(KiwixRoot + "/catalog/v2/root.xml")))
            .Build();

        var catalogBook = BuildBook("test_en_catalog", "Catalog test", CatalogBookId);
        CatalogBookBytes = catalogBook;
        stub.AddBook(CatalogBookId, CatalogFileName, "test_en_catalog", "Catalog test", new DateOnly(2026, 11, 1), catalogBook);

        var damaged = BuildBook("test_en_damaged", "Damaged test", CorruptBookId);
        var served = (byte[])damaged.Clone();
        served[^40] ^= 0xFF;
        stub.AddBook(CorruptBookId, CorruptFileName, "test_en_damaged", "Damaged test", new DateOnly(2026, 11, 1), damaged, served);

        stub.AddBook(UpdateBookId, UpdateFileName, "test_en_update", "Update test", new DateOnly(2026, 11, 1), BuildBook("test_en_update", "Update test", UpdateBookId));
    }

    public byte[] CatalogBookBytes { get; }

    public KiwixDownloadStub Stub => stub;

    public string LibraryPath => library;

    public Uri KiwixEndpoint => new($"http://{kiwix.Hostname}:{kiwix.GetMappedPublicPort(KiwixPort)}");

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await stub.StartAsync();
        await kiwix.StartAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await kiwix.DisposeAsync();
        await stub.DisposeAsync();

        try
        {
            Directory.Delete(library, recursive: true);
        }
        catch (IOException)
        {
            // A file still held by the host on Windows; the temp directory is cleaned up eventually.
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Orbis:KiwixEndpoint", KiwixEndpoint.ToString());
        builder.UseSetting("Orbis:LibraryPath", library);
        builder.UseSetting("Orbis:CatalogUrl", stub.CatalogUrl.ToString());
        builder.UseSetting("Orbis:RequireHttpsMirrors", "false");
        builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton<IEmbeddingService, WordEmbeddingService>()));
    }

    public static byte[] BuildBook(string name, string title, Guid uuid, string date = "2026-11-01")
    {
        return new TestZimBuilder { Uuid = uuid }
            .Add('C', "Main", $"<html><body><p>{title}.</p></body></html>")
            .AddFrontArticleListing("Main")
            .AddMetadata("Name", name)
            .AddMetadata("Title", title)
            .AddMetadata("Flavour", "nopic")
            .AddMetadata("Language", "eng")
            .AddMetadata("Date", date)
            .Build();
    }

    /// <param name="uuid">A different id makes a newer build of the same book (same name, so the same slug).</param>
    public static byte[] BuildSurvivalBook(Guid? uuid = null, string date = "2026-10-01")
    {
        return new TestZimBuilder { Uuid = uuid ?? Guid.Parse("5198c709-7c5b-169d-2fba-b93695942782") }
            .Add('C', "Water_purification",
                "<html><head><title>Water purification</title></head><body><p>Boiling water kills most pathogens.</p>" +
                "<h2 id=\"Boiling\">Boiling</h2><p>Boil for one minute.</p><script>document.title='x'</script></body></html>",
                title: "Water purification")
            .Add('C', "Sofia", "<html><body><table class=\"infobox\"><tr><td><span class=\"geo\">42.6975; 23.3242</span></td></tr></table>" +
                "<p>Sofia is the capital and largest city of Bulgaria, at the foot of Vitosha mountain.</p></body></html>")
            .AddRedirect('C', "Boiling_water", "Water_purification", "Boiling water")
            .AddFrontArticleListing("Water_purification", "Sofia")
            .AddMetadata("Name", BookSlug)
            .AddMetadata("Title", "Survival test")
            .AddMetadata("Language", "eng")
            .AddMetadata("Date", date)
            .AddMetadata("Description", "A tiny test library")
            .AddMetadata("Counter", "text/html=2")
            .Build();
    }
}
