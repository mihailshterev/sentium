using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Sentium.Setup.Endpoints;

/// <summary>
/// The wizard's only credential: the one-time token the installer script put in the URL it opened. It is exchanged
/// once for an HttpOnly, SameSite=Strict cookie holding its hash, which every other endpoint requires.
/// </summary>
internal sealed class SetupSession(IOptions<SetupOptions> options)
{
    public const string CookieName = "sentium_setup";

    public bool IsValidToken(string? token)
    {
        var expected = options.Value.Token;
        return !string.IsNullOrEmpty(expected) && !string.IsNullOrEmpty(token) && FixedTimeEquals(Hash(token), Hash(expected));
    }

    public void Start(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Append(CookieName, Hash(options.Value.Token), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            // The wizard is plain HTTP on 127.0.0.1; a Secure cookie would never come back.
            Secure = false,
            Path = "/",
            IsEssential = true,
        });
    }

    public bool IsSignedIn(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var expected = options.Value.Token;
        return !string.IsNullOrEmpty(expected)
            && request.Cookies.TryGetValue(CookieName, out var cookie)
            && FixedTimeEquals(cookie, Hash(expected));
    }

    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static bool FixedTimeEquals(string left, string right)
    {
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(left), Encoding.ASCII.GetBytes(right));
    }
}
