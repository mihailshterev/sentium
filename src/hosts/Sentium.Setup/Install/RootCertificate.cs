using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Sentium.Setup.Install;

/// <summary>
/// The installation's Caddy root certificate, which the script copies out of the caddy container once it exists.
/// </summary>
internal static class RootCertificate
{
    public static X509Certificate2? FromPem(string? pem)
    {
        if (string.IsNullOrWhiteSpace(pem))
        {
            return null;
        }

        try
        {
            return X509Certificate2.CreateFromPem(pem);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// <c>AB:CD:…</c>, the form certificate dialogs show, so it can be compared on each device.
    /// </summary>
    public static string Fingerprint(X509Certificate2 certificate)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        var hex = certificate.GetCertHashString(HashAlgorithmName.SHA256);
        return string.Join(':', Enumerable.Range(0, hex.Length / 2).Select(i => hex.Substring(i * 2, 2)));
    }
}
