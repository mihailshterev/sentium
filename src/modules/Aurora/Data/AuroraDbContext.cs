using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Sentium.Aurora.Common;
using Sentium.Aurora.Contracts;
using Sentium.Aurora.Entities;
using Sentium.Infrastructure.Security;

namespace Sentium.Aurora.Data;

/// <summary>
/// Daily Brief store (schema <c>aurora</c>). Like Nuntius, a Sovereign does NOT bypass the per-user filter: a brief
/// is private to its owner. Only system scopes (the worker's sweep, retention, user removal) see every row.
/// </summary>
internal sealed class AuroraDbContext : DbContext
{
    public const string Schema = "aurora";

    private const int EnumMaxLength = 16;

    private static readonly JsonSerializerOptions SectionsJsonOptions = new(JsonSerializerDefaults.Web);

    public AuroraDbContext(DbContextOptions<AuroraDbContext> options, ICurrentUser currentUser) : base(options)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        ScopeUserId = currentUser.UserId ?? Guid.Empty;
        IsSystemScope = currentUser.IsSystem;
    }

    public DbSet<DailyBrief> DailyBriefs => Set<DailyBrief>();

    private Guid ScopeUserId { get; }

    private bool IsSystemScope { get; }

    public static string SerializeSections(IReadOnlyList<DailyBriefSection> sections) => JsonSerializer.Serialize(sections, SectionsJsonOptions);

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(Schema);

        builder.Entity<DailyBrief>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedNever();
            entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(EnumMaxLength);
            entity.Property(e => e.Trigger).HasConversion<string>().HasMaxLength(EnumMaxLength);
            entity.Property(e => e.Narrative).HasMaxLength(AuroraLimits.NarrativeMax);

            entity.Property(e => e.Sections)
                .HasConversion(
                    v => SerializeSections(v),
                    v => DeserializeSections(v),
                    new ValueComparer<IReadOnlyList<DailyBriefSection>>(
                        (a, b) => SerializeSections(a!) == SerializeSections(b!),
                        v => SerializeSections(v).GetHashCode(StringComparison.Ordinal),
                        v => DeserializeSections(SerializeSections(v))))
                .HasColumnType("jsonb");

            // One brief per user and local day: the claim upserts against it, so a scheduled and a manual generation never
            // run at the same time.
            entity.HasIndex(e => new { e.UserId, e.Date }).IsUnique();
            entity.HasIndex(e => e.Date);

            entity.HasQueryFilter(e => IsSystemScope || e.UserId == ScopeUserId);
        });
    }

    private static List<DailyBriefSection> DeserializeSections(string json)
    {
        return JsonSerializer.Deserialize<List<DailyBriefSection>>(json, SectionsJsonOptions) ?? [];
    }
}
