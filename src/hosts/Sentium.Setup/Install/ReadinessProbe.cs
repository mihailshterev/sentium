using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;

namespace Sentium.Setup.Install;

/// <summary>
/// Proves the installation works end to end the way a browser will use it: TLS through Caddy on the published port,
/// for the configured host name, trusted through the installation's own root certificate, reaching Sentium.Web.
/// </summary>
internal sealed class ReadinessProbe(IOptions<SetupOptions> options, ILogger<ReadinessProbe> logger)
{
    private const string ProbePath = "/api/identity/account/registration";
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    public async Task<Readiness> CheckAsync(string hostname, int httpsPort, X509Certificate2? root, CancellationToken ct)
    {
        var url = httpsPort == 443 ? $"https://{hostname}" : $"https://{hostname}:{httpsPort}";
        if (root is null)
        {
            return new Readiness(false, url, "Waiting for Caddy to create the installation's certificate authority.");
        }

        using var handler = new SocketsHttpHandler
        {
            ConnectTimeout = ConnectTimeout,
            // The host name only exists on the LAN's DNS (or not yet at all): connect to the host itself, keep the
            // name for SNI and the certificate check.
            ConnectCallback = (_, token) => ConnectToHostAsync(httpsPort, token),
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, presented, errors) => IsTrusted(certificate, presented, errors, root),
            },
        };
        using var client = new HttpClient(handler) { Timeout = RequestTimeout };

        try
        {
            using var response = await client.GetAsync(new Uri(url + ProbePath), ct);
            return response.IsSuccessStatusCode
                ? new Readiness(true, url, "Sentium answers over HTTPS.")
                : new Readiness(false, url, $"Sentium is starting (HTTP {(int)response.StatusCode}).");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or SocketException)
        {
            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug(e, "Readiness probe of {Url} failed.", url);
            }

            return new Readiness(false, url, "Waiting for Sentium to answer over HTTPS.");
        }
    }

    private async ValueTask<Stream> ConnectToHostAsync(int port, CancellationToken ct)
    {
        Socket? socket = new(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(options.Value.HostGateway, port, ct);
            var stream = new NetworkStream(socket, ownsSocket: true);
            socket = null;
            return stream;
        }
        finally
        {
            socket?.Dispose();
        }
    }

    private static bool IsTrusted(X509Certificate? certificate, X509Chain? presented, SslPolicyErrors errors, X509Certificate2 root)
    {
        if (certificate is null || errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch))
        {
            return false;
        }

        using var leaf = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        // Caddy signs with an intermediate it sends in the handshake; the root alone cannot reach the leaf.
        if (presented is not null)
        {
            foreach (var element in presented.ChainElements)
            {
                chain.ChainPolicy.ExtraStore.Add(element.Certificate);
            }
        }

        return chain.Build(leaf);
    }
}
