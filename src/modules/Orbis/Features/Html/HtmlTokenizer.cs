using System.Net;

namespace Sentium.Orbis.Features.Html;

/// <summary>
/// A forgiving, allocation-light HTML tokenizer for text extraction - not a conforming HTML5 parser. It starts after
/// <c>&lt;body&gt;</c> when there is one, drops comments, doctypes and raw-text elements (script, style) whole,
/// and treats a stray <c>&lt;</c> as text.
/// </summary>
internal sealed class HtmlTokenizer
{
    private static readonly string[] RawTextElements = ["script", "style", "textarea", "title", "xmp"];

    private readonly string html;
    private int position;

    public HtmlTokenizer(string html)
    {
        ArgumentNullException.ThrowIfNull(html);

        this.html = html;
        var body = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
        position = body < 0 ? 0 : body;
    }

    public bool TryNext(out HtmlToken token)
    {
        while (position < html.Length)
        {
            if (html[position] != '<')
            {
                var end = html.IndexOf('<', position);
                if (end < 0)
                {
                    end = html.Length;
                }

                var text = html.AsSpan(position, end - position);
                position = end;
                token = new HtmlToken(HtmlTokenKind.Text, string.Empty, text.Contains('&') ? WebUtility.HtmlDecode(text.ToString()) : text.ToString());
                return true;
            }

            if (TrySkipMarkup())
            {
                continue;
            }

            if (TryReadTag(out token))
            {
                // A raw-text element (script, style) is dropped whole, its end tag included, so callers never see it.
                if (token.Kind == HtmlTokenKind.StartTag && !token.SelfClosing && Array.IndexOf(RawTextElements, token.Name) >= 0)
                {
                    SkipRawText(token.Name);
                    continue;
                }

                return true;
            }

            token = new HtmlToken(HtmlTokenKind.Text, string.Empty, "<");
            position++;
            return true;
        }

        token = default;
        return false;
    }

    private bool TrySkipMarkup()
    {
        if (html.AsSpan(position).StartsWith("<!--", StringComparison.Ordinal))
        {
            var end = html.IndexOf("-->", position + 4, StringComparison.Ordinal);
            position = end < 0 ? html.Length : end + 3;
            return true;
        }

        if (position + 1 < html.Length && html[position + 1] is '!' or '?')
        {
            var end = html.IndexOf('>', position);
            position = end < 0 ? html.Length : end + 1;
            return true;
        }

        return false;
    }

    private bool TryReadTag(out HtmlToken token)
    {
        token = default;
        var cursor = position + 1;
        var isEnd = cursor < html.Length && html[cursor] == '/';
        if (isEnd)
        {
            cursor++;
        }

        var nameStart = cursor;
        while (cursor < html.Length && (char.IsAsciiLetterOrDigit(html[cursor]) || html[cursor] is '-' or ':'))
        {
            cursor++;
        }

        if (cursor == nameStart || !char.IsAsciiLetter(html[nameStart]))
        {
            return false;
        }

        var name = html[nameStart..cursor].ToLowerInvariant();
        string? id = null;
        string? cssClass = null;
        string? style = null;
        var selfClosing = false;

        while (cursor < html.Length && html[cursor] != '>')
        {
            var c = html[cursor];
            if (char.IsWhiteSpace(c))
            {
                cursor++;
                continue;
            }

            if (c == '/')
            {
                selfClosing = true;
                cursor++;
                continue;
            }

            var attributeStart = cursor;
            while (cursor < html.Length && !char.IsWhiteSpace(html[cursor]) && html[cursor] is not ('=' or '>' or '/'))
            {
                cursor++;
            }

            var attribute = html.AsSpan(attributeStart, cursor - attributeStart);
            string? value = null;

            if (cursor < html.Length && html[cursor] == '=')
            {
                cursor++;
                value = ReadAttributeValue(ref cursor);
            }

            if (value is not null && !isEnd)
            {
                if (attribute.Equals("id", StringComparison.OrdinalIgnoreCase))
                {
                    id = WebUtility.HtmlDecode(value);
                }
                else if (attribute.Equals("class", StringComparison.OrdinalIgnoreCase))
                {
                    cssClass = value;
                }
                else if (attribute.Equals("style", StringComparison.OrdinalIgnoreCase))
                {
                    style = value;
                }
            }

            selfClosing = false;
        }

        position = Math.Min(cursor + 1, html.Length);
        token = new HtmlToken(isEnd ? HtmlTokenKind.EndTag : HtmlTokenKind.StartTag, name, string.Empty, id, cssClass, style, selfClosing);
        return true;
    }

    private string ReadAttributeValue(ref int cursor)
    {
        if (cursor < html.Length && html[cursor] is '"' or '\'')
        {
            var quote = html[cursor];
            var end = html.IndexOf(quote, cursor + 1);
            if (end < 0)
            {
                end = html.Length;
            }

            var quoted = html[(cursor + 1)..end];
            cursor = Math.Min(end + 1, html.Length);
            return quoted;
        }

        var start = cursor;
        while (cursor < html.Length && !char.IsWhiteSpace(html[cursor]) && html[cursor] != '>')
        {
            cursor++;
        }

        return html[start..cursor];
    }

    private void SkipRawText(string name)
    {
        var closing = "</" + name;
        var end = html.IndexOf(closing, position, StringComparison.OrdinalIgnoreCase);
        if (end < 0)
        {
            position = html.Length;
            return;
        }

        var close = html.IndexOf('>', end);
        position = close < 0 ? html.Length : close + 1;
    }
}
