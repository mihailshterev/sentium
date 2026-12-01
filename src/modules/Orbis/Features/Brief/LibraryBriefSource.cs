using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sentium.Aurora.Contracts;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Html;

namespace Sentium.Orbis.Features.Brief;

/// <summary>
/// "From the library": one article a day, different for every household member and stable for the day, picked from
/// the intro index (so only once a book has been indexed). A pick lands on a random id and takes the next substantial
/// intro of an active book, which is cheap even with millions of rows.
/// </summary>
internal sealed class LibraryBriefSource(OrbisDbContext db, LibraryGate gate) : IDailyBriefSource
{
    private const int MinIntroChars = 400;
    private const int DetailChars = 280;

    public int Order => 60;

    public async Task<DailyBriefSection?> CollectAsync(DailyBriefContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!await gate.IsOnAsync(ct))
        {
            return null;
        }

        var range = await db.Intros
            .GroupBy(_ => 1)
            .Select(g => new { Min = g.Min(i => i.Id), Max = g.Max(i => i.Id) })
            .FirstOrDefaultAsync(ct);
        if (range is null)
        {
            return null;
        }

        var start = range.Min + (long)(Seed(context) % (ulong)(range.Max - range.Min + 1));
        var pick = await Pick(start).FirstOrDefaultAsync(ct) ?? await Pick(range.Min).FirstOrDefaultAsync(ct);
        if (pick is null)
        {
            return null;
        }

        var item = new DailyBriefItem(
            pick.Title,
            DailyBriefTone.Neutral,
            HtmlTextExtractor.Truncate(pick.Intro.Replace('\n', ' '), DetailChars),
            OrbisLinks.Article(pick.Slug, pick.Path));

        return new DailyBriefSection("library", "From the library", [item]);
    }

    private IQueryable<BriefPick> Pick(long fromId)
    {
        return db.Intros.AsNoTracking()
            .Where(i => i.Id >= fromId && i.Intro.Length >= MinIntroChars)
            .Join(db.Books.Where(b => b.Status == BookStatus.Active), i => i.BookId, b => b.Id, (i, b) => new BriefPick { Id = i.Id, Title = i.Title, Intro = i.Intro, Path = i.Path, Slug = b.Slug })
            .OrderBy(x => x.Id);
    }

    private static ulong Seed(DailyBriefContext context)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{context.UserId:N}:{context.Today:yyyy-MM-dd}"));
        return BitConverter.ToUInt64(hash, 0);
    }

    private sealed class BriefPick
    {
        public long Id { get; init; }

        public string Title { get; init; } = string.Empty;

        public string Intro { get; init; } = string.Empty;

        public string Path { get; init; } = string.Empty;

        public string Slug { get; init; } = string.Empty;
    }
}
