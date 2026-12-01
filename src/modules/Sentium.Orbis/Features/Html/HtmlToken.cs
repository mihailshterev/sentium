namespace Sentium.Orbis.Features.Html;

/// <summary>
/// One tokenizer step. Tag names are lower-case; <see cref="Text"/> is entity-decoded. Only the attributes text
/// extraction needs are kept.
/// </summary>
internal readonly record struct HtmlToken(
    HtmlTokenKind Kind,
    string Name,
    string Text,
    string? Id = null,
    string? Class = null,
    string? Style = null,
    bool SelfClosing = false)
{
    public bool HasClass(string name)
    {
        if (Class is null)
        {
            return false;
        }

        foreach (var token in Class.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(token, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
