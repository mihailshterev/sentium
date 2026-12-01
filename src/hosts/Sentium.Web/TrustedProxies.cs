using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace Sentium.Web;

/// <summary>
/// Reads the client address and scheme from <c>X-Forwarded-For</c>/<c>X-Forwarded-Proto</c>, but only on requests that
/// come from <c>ForwardedHeaders:KnownNetworks</c> - the network the TLS proxy (Caddy) shares with this host alone.
/// Trusting every peer instead would let any container on a shared network claim a fresh client address per request
/// and slip past the per-address sign-in rate limit. With no networks configured (development), the headers are
/// trusted from loopback only, the framework default.
/// </summary>
internal static class TrustedProxies
{
    private const string KnownNetworksKey = "ForwardedHeaders:KnownNetworks";

    public static IHostApplicationBuilder AddSentiumForwardedHeaders(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var networks = builder.Configuration.GetSection(KnownNetworksKey).Get<string[]>() ?? [];

        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            if (networks.Length == 0)
            {
                return;
            }

            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var network in networks)
            {
                options.KnownIPNetworks.Add(IPNetwork.Parse(network));
            }
        });

        return builder;
    }
}
