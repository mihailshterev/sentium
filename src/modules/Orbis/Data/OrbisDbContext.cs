using Microsoft.EntityFrameworkCore;
using Sentium.Orbis.Common;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Data;

/// <summary>
/// The library catalogue (schema <c>orbis</c>). The library is shared by the household, so there is no per-user
/// filter; only Sovereigns change it, which the controllers enforce.
/// </summary>
internal sealed class OrbisDbContext(DbContextOptions<OrbisDbContext> options) : DbContext(options)
{
    public const string Schema = "orbis";

    /// <summary>
    /// Must match the embedding model's output and Codex's vector store (768): intros are embedded through Codex'
    /// <c>IEmbeddingService</c>. A model of another size needs a migration; one of the same size is re-embedded.
    /// </summary>
    public const int EmbeddingDimensions = 768;

    public DbSet<Book> Books => Set<Book>();

    public DbSet<CatalogEntry> CatalogEntries => Set<CatalogEntry>();

    public DbSet<CatalogState> CatalogStates => Set<CatalogState>();

    public DbSet<BookDownload> Downloads => Set<BookDownload>();

    public DbSet<ArticleIntro> Intros => Set<ArticleIntro>();

    public DbSet<IntroIndexProgress> IntroProgress => Set<IntroIndexProgress>();

    public DbSet<MapPlace> MapPlaces => Set<MapPlace>();

    public DbSet<MapPlaceIndex> MapPlaceIndexes => Set<MapPlaceIndex>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);
        builder.HasPostgresExtension("vector");

        builder.Entity<Book>(entity =>
        {
            entity.ToTable("books");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FileName).IsRequired().HasMaxLength(OrbisLimits.FileNameMax);
            entity.Property(e => e.Slug).IsRequired().HasMaxLength(OrbisLimits.FileNameMax);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Flavour).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(OrbisLimits.TitleMax);
            entity.Property(e => e.Description).IsRequired().HasMaxLength(OrbisLimits.DescriptionMax);
            entity.Property(e => e.Language).IsRequired().HasMaxLength(OrbisLimits.LanguageMax);
            entity.Property(e => e.Creator).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Publisher).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Tags).IsRequired().HasMaxLength(OrbisLimits.TagsMax);
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.Source).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.LastError).HasMaxLength(OrbisLimits.ErrorMax);

            entity.HasIndex(e => e.FileName).IsUnique();
            entity.HasIndex(e => e.ZimId);
            entity.HasIndex(e => new { e.Slug, e.Status });
        });

        builder.Entity<CatalogEntry>(entity =>
        {
            entity.ToTable("catalog_entries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Flavour).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(OrbisLimits.TitleMax);
            entity.Property(e => e.Summary).IsRequired().HasMaxLength(OrbisLimits.DescriptionMax);
            entity.Property(e => e.Language).IsRequired().HasMaxLength(OrbisLimits.LanguageMax);
            entity.Property(e => e.Category).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Tags).IsRequired().HasMaxLength(OrbisLimits.TagsMax);
            entity.Property(e => e.Meta4Url).IsRequired().HasMaxLength(OrbisLimits.UrlMax);
            entity.Property(e => e.IllustrationPath).HasMaxLength(OrbisLimits.UrlMax);

            entity.HasIndex(e => new { e.Name, e.Flavour });
            entity.HasIndex(e => e.Language);
            entity.HasIndex(e => e.Category);
        });

        builder.Entity<CatalogState>(entity =>
        {
            entity.ToTable("catalog_state");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.LastError).HasMaxLength(OrbisLimits.ErrorMax);
        });

        builder.Entity<BookDownload>(entity =>
        {
            entity.ToTable("downloads");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Flavour).IsRequired().HasMaxLength(OrbisLimits.NameMax);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(OrbisLimits.TitleMax);
            entity.Property(e => e.Language).IsRequired().HasMaxLength(OrbisLimits.LanguageMax);
            entity.Property(e => e.Meta4Url).IsRequired().HasMaxLength(OrbisLimits.UrlMax);
            entity.Property(e => e.FileName).HasMaxLength(OrbisLimits.FileNameMax);
            entity.Property(e => e.Sha256).HasMaxLength(64);
            entity.Property(e => e.State).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.LastError).HasMaxLength(OrbisLimits.ErrorMax);

            entity.HasIndex(e => new { e.State, e.CreatedAt });
            entity.HasIndex(e => new { e.Name, e.Flavour });
        });

        builder.Entity<ArticleIntro>(entity =>
        {
            entity.ToTable("article_intros");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).UseIdentityAlwaysColumn();
            entity.Property(e => e.Path).IsRequired().HasMaxLength(OrbisLimits.PathMax);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(OrbisLimits.TitleMax);
            entity.Property(e => e.Intro).IsRequired();
            entity.Property(e => e.IntroHash).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Embedding).HasColumnType($"halfvec({EmbeddingDimensions})");
            entity.Property(e => e.EmbeddingModel).IsRequired().HasMaxLength(255);

            entity.HasIndex(e => new { e.BookId, e.Path }).IsUnique();
            entity.HasIndex(e => e.EmbeddingModel);
            entity.HasIndex(e => new { e.Latitude, e.Longitude }).HasFilter("\"Latitude\" IS NOT NULL");
            entity.HasIndex(e => e.Embedding)
                .HasMethod("hnsw")
                .HasOperators("halfvec_cosine_ops");

            entity.HasOne<Book>()
                .WithMany()
                .HasForeignKey(e => e.BookId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<IntroIndexProgress>(entity =>
        {
            entity.ToTable("intro_index_progress");
            entity.HasKey(e => e.BookId);
            entity.Property(e => e.BookId).ValueGeneratedNever();
            entity.Property(e => e.State).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.LastError).HasMaxLength(OrbisLimits.ErrorMax);

            entity.HasOne<Book>()
                .WithOne()
                .HasForeignKey<IntroIndexProgress>(e => e.BookId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MapPlace>(entity =>
        {
            entity.ToTable("map_places");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).UseIdentityAlwaysColumn();
            entity.Property(e => e.MapFile).IsRequired().HasMaxLength(OrbisLimits.FileNameMax);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(OrbisLimits.TitleMax);
            entity.Property(e => e.NameEn).HasMaxLength(OrbisLimits.TitleMax);
            entity.Property(e => e.Kind).IsRequired().HasMaxLength(OrbisLimits.PlaceKindMax);
            entity.Property(e => e.KindDetail).HasMaxLength(OrbisLimits.PlaceKindMax);
            entity.Property(e => e.SearchText).IsRequired();

            entity.HasIndex(e => e.MapFile);
        });

        builder.Entity<MapPlaceIndex>(entity =>
        {
            entity.ToTable("map_place_indexes");
            entity.HasKey(e => e.MapFile);
            entity.Property(e => e.MapFile).HasMaxLength(OrbisLimits.FileNameMax);
            entity.Property(e => e.State).HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.LastError).HasMaxLength(OrbisLimits.ErrorMax);
        });
    }
}
