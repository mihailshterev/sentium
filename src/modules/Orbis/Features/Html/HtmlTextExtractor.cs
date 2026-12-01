using System.Globalization;
using System.Text;

namespace Sentium.Orbis.Features.Html;

/// <summary>
/// Turns a ZIM article page into plain text, split into sections at <c>h2</c>/<c>h3</c>. Tuned for mwoffliner's
/// Wikipedia pages (citation markers, navboxes, reference lists and the ZIM footer are dropped) but generic enough for
/// Stack Exchange, Gutenberg or DevDocs pages, whose first section simply becomes the lead.
/// </summary>
internal static class HtmlTextExtractor
{
    private const int MinLeadChars = 80;

    private static readonly HashSet<string> SkippedElements =
    [
        "head", "script", "style", "noscript", "template", "svg", "math", "button", "form", "input", "select", "nav",
        "iframe", "object", "video", "audio", "canvas", "map",
    ];

    private static readonly string[] SkippedClasses =
    [
        "reference", "mw-ref", "mw-references-wrap", "reflist", "references", "navbox", "navbox-styles", "zim-footer",
        "mw-editsection", "hatnote", "metadata", "noprint", "catlinks", "mw-cite-backlink", "sistersitebox", "toc",
        "mw-jump-link", "shortdescription", "mw-empty-elt",
    ];

    private static readonly HashSet<string> BlockElements =
    [
        "p", "div", "section", "article", "ul", "ol", "dl", "dt", "dd", "blockquote", "pre", "figure", "figcaption",
        "table", "tr", "br", "hr", "header", "footer", "main", "aside", "details", "summary", "h1", "h4", "h5", "h6",
        "caption", "tbody", "thead",
    ];

    private static readonly HashSet<string> VoidElements = ["br", "hr", "img", "meta", "link", "input", "wbr", "source", "area", "col", "base", "embed", "track"];

    public static ArticleText Extract(string html) => Run(html, leadOnly: false);

    /// <summary>
    /// Only the opening prose, stopping at the first <c>h2</c> once there is enough of it; much cheaper on long
    /// articles. Pages without a real lead fall back to their first prose until <paramref name="maxChars"/>.
    /// </summary>
    public static string ExtractLead(string html, int maxChars)
        => Truncate(Run(html, leadOnly: true, maxChars).Lead, maxChars);

    /// <summary>
    /// <see cref="ExtractLead"/> plus the article's coordinates, which sit in the lead's infobox.
    /// </summary>
    public static (string Lead, GeoPoint? Coordinates) ExtractIntro(string html, int maxChars)
    {
        var text = Run(html, leadOnly: true, maxChars);
        return (Truncate(text.Lead, maxChars), text.Coordinates);
    }

    public static string Truncate(string text, int maxChars)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length <= maxChars)
        {
            return text;
        }

        var cut = text.LastIndexOfAny([' ', '\n'], Math.Max(0, maxChars - 1));
        return string.Concat(text.AsSpan(0, cut > maxChars / 2 ? cut : maxChars).TrimEnd(), "…");
    }

    private static ArticleText Run(string html, bool leadOnly, int leadBudget = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(html);

        var state = new ExtractionState();
        var tokenizer = new HtmlTokenizer(html);

        while (tokenizer.TryNext(out var token))
        {
            if (state.Skip(token))
            {
                continue;
            }

            switch (token.Kind)
            {
                case HtmlTokenKind.Text:
                    state.Append(token.Text);
                    break;
                case HtmlTokenKind.StartTag:
                    if (leadOnly && token.Name == "h2" && state.LeadLength >= MinLeadChars)
                    {
                        return state.Finish();
                    }

                    state.Open(token, SkippedElements.Contains(token.Name) || IsHidden(token) || SkippedClasses.Any(token.HasClass));
                    break;
                default:
                    state.Close(token);
                    break;
            }

            // Raw text shrinks when whitespace is collapsed, so read well past the budget before truncating.
            if (leadOnly && state.LeadLength >= leadBudget * 2L)
            {
                break;
            }
        }

        return state.Finish();
    }

    private static bool IsHidden(HtmlToken token)
        => token.Style is { } style && style.Replace(" ", string.Empty, StringComparison.Ordinal).Contains("display:none", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// One block per line, no blank lines: compact text is what a small model's context needs. Lines left with only
    /// a list marker, a cell separator or zero-width spaces (template residue) are dropped.
    /// </summary>
    private static string Normalize(StringBuilder text)
    {
        var result = new StringBuilder(text.Length);

        foreach (var raw in text.ToString().Split('\n'))
        {
            var line = raw.Trim().Trim('​').TrimEnd('|', ' ');
            if (line.Length == 0 || line == "-")
            {
                continue;
            }

            result.Append(line).Append('\n');
        }

        return result.ToString().TrimEnd();
    }

    private static bool TryParseGeo(string text, out GeoPoint point)
    {
        point = default;
        var parts = text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude)
            && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude)
            && latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180)
        {
            point = new GeoPoint(latitude, longitude);
            return true;
        }

        return false;
    }

    /// <summary>
    /// The mutable state of one extraction pass: the element being skipped (with its nesting depth), table and
    /// <c>pre</c> depth, the heading being captured, and the section builders.
    /// </summary>
    private sealed class ExtractionState
    {
        private readonly List<ArticleTextSection> sections = [];
        private readonly StringBuilder full = new();
        private readonly StringBuilder prose = new();
        private readonly StringBuilder heading = new();
        private readonly StringBuilder geo = new();

        private string? skipName;
        private int skipDepth;
        private int tableDepth;
        private int preDepth;
        private string? headingName;
        private string? headingAnchor;
        private bool inGeo;
        private GeoPoint? coordinates;
        private string? lead;

        private string sectionHeading = string.Empty;
        private int sectionLevel = 1;
        private string? sectionAnchor;

        public int LeadLength => (lead?.Length ?? 0) + prose.Length;

        /// <summary>
        /// While inside a skipped element, swallows the token (tracking nested elements of the same name).
        /// </summary>
        public bool Skip(HtmlToken token)
        {
            if (skipName is null)
            {
                return false;
            }

            if (token.Name == skipName)
            {
                if (token.Kind == HtmlTokenKind.StartTag && !token.SelfClosing)
                {
                    skipDepth++;
                }
                else if (token.Kind == HtmlTokenKind.EndTag && --skipDepth == 0)
                {
                    skipName = null;
                }
            }

            return true;
        }

        public void Append(string text)
        {
            if (headingName is not null)
            {
                heading.Append(text);
                return;
            }

            if (inGeo)
            {
                geo.Append(text);
            }

            var value = preDepth > 0 ? text : CollapseWhitespace(text);
            full.Append(value);
            if (tableDepth == 0)
            {
                prose.Append(value);
            }
        }

        public void Open(HtmlToken token, bool skip)
        {
            if (skip)
            {
                if (!token.SelfClosing && !VoidElements.Contains(token.Name))
                {
                    skipName = token.Name;
                    skipDepth = 1;
                }

                return;
            }

            switch (token.Name)
            {
                case "h1" or "h2" or "h3":
                    headingName = token.Name;
                    headingAnchor = token.Id;
                    heading.Clear();
                    return;
                case "table":
                    tableDepth++;
                    break;
                case "pre":
                    preDepth++;
                    break;
                case "li":
                    Break();
                    Write("- ");
                    return;
                case "span" when coordinates is null && token.HasClass("geo"):
                    inGeo = true;
                    geo.Clear();
                    return;
            }

            if (BlockElements.Contains(token.Name))
            {
                Break();
            }
        }

        public void Close(HtmlToken token)
        {
            if (headingName is not null)
            {
                if (token.Name == headingName)
                {
                    FinishHeading();
                }

                return;
            }

            switch (token.Name)
            {
                case "table":
                    tableDepth = Math.Max(0, tableDepth - 1);
                    break;
                case "pre":
                    preDepth = Math.Max(0, preDepth - 1);
                    break;
                case "td" or "th":
                    Write(" | ");
                    return;
                case "span" when inGeo:
                    inGeo = false;
                    if (TryParseGeo(geo.ToString(), out var point))
                    {
                        coordinates = point;
                    }

                    return;
            }

            if (BlockElements.Contains(token.Name) || token.Name == "li")
            {
                Break();
            }
        }

        public ArticleText Finish()
        {
            if (headingName is not null)
            {
                FinishHeading();
            }

            CloseSection();
            return new ArticleText(lead ?? string.Empty, sections, coordinates);
        }

        private void FinishHeading()
        {
            var text = CollapseWhitespace(heading.ToString()).Trim();
            var level = headingName == "h3" ? 3 : 2;
            var isTitle = headingName == "h1";
            headingName = null;

            if (isTitle || text.Length == 0)
            {
                return;
            }

            CloseSection();
            sectionHeading = text;
            sectionLevel = level;
            sectionAnchor = headingAnchor;
        }

        private void CloseSection()
        {
            var text = Normalize(full);

            // The lead is the opening prose, topped up from the following sections while it is too short to say what
            // the page is about (a page that opens with a heading or a one-line question).
            if ((lead?.Length ?? 0) < MinLeadChars)
            {
                var leadText = Normalize(prose);
                if (leadText.Length > 0)
                {
                    lead = lead is null ? leadText : $"{lead}\n{leadText}";
                }
            }

            // Headed sections are kept even when empty (a heading whose content is all in subsections), so the outline
            // stays complete.
            if (text.Length > 0 || sectionHeading.Length > 0 || sections.Count == 0)
            {
                sections.Add(new ArticleTextSection(sectionHeading, sectionLevel, sectionAnchor, text));
            }

            full.Clear();
            prose.Clear();
        }

        private void Break()
        {
            full.Append('\n');
            prose.Append('\n');
        }

        private void Write(string text)
        {
            full.Append(text);
            if (tableDepth == 0)
            {
                prose.Append(text);
            }
        }

        private static string CollapseWhitespace(string text)
        {
            var builder = new StringBuilder(text.Length);
            var space = false;
            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c))
                {
                    space = true;
                    continue;
                }

                if (space)
                {
                    builder.Append(' ');
                }

                space = false;
                builder.Append(c);
            }

            if (space)
            {
                builder.Append(' ');
            }

            return builder.ToString();
        }
    }
}
