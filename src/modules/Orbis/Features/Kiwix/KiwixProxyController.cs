using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Kiwix;

/// <summary>
/// The portal's reader: streams kiwix-serve's article pages, which run on an internal network with no route from the
/// browser, behind the normal sign-in. kiwix' own Content-Security-Policy allows scripts; it is replaced by a sandbox
/// with scripts off, so a page from an archive (third-party content) can never run code in the portal's origin. Only the
/// paths the reader needs are forwarded, not kiwix' whole UI.
/// </summary>
[ApiController]
[Authorize]
[Route(OrbisRoutes.Prefix + "/kiwix")]
[RequiresLibrary]
internal sealed class KiwixProxyController(IHttpClientFactory httpClientFactory, IOptions<OrbisOptions> options) : ControllerBase
{
    public const string HttpClientName = "orbis-kiwix-proxy";

    private const string ContentSecurityPolicy =
        "sandbox allow-same-origin; " +
        "default-src 'self'; " +
        "script-src 'none'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; " +
        "media-src 'self'; " +
        "font-src 'self' data:; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'none'; " +
        "frame-ancestors 'self'";

    private static readonly string[] ForwardedPrefixes = ["content/", "catch/", "skin/"];

    private static readonly string[] ForwardedRequestHeaders = ["Range", "If-None-Match", "If-Modified-Since", "Accept-Language"];

    private static readonly string[] CopiedResponseHeaders = ["Content-Type", "Content-Range", "Accept-Ranges", "ETag", "Last-Modified", "Location"];

    [HttpGet("{**path}")]
    [HttpHead("{**path}")]
    public async Task ProxyAsync(string path, CancellationToken ct)
    {
        if (!options.Value.IsConfigured || !ForwardedPrefixes.Any(p => path.StartsWith(p, StringComparison.Ordinal)) || path.Contains("..", StringComparison.Ordinal))
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        using var request = new HttpRequestMessage(new HttpMethod(Request.Method), $"{OrbisRoutes.KiwixRoot}/{path}{Request.QueryString}");
        foreach (var header in ForwardedRequestHeaders)
        {
            if (Request.Headers.TryGetValue(header, out var value))
            {
                request.Headers.TryAddWithoutValidation(header, value.ToArray());
            }
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        HttpResponseMessage upstream;
        try
        {
            upstream = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (HttpRequestException)
        {
            Response.StatusCode = StatusCodes.Status502BadGateway;
            return;
        }

        using (upstream)
        {
            Response.StatusCode = (int)upstream.StatusCode;
            foreach (var header in CopiedResponseHeaders)
            {
                if (upstream.Headers.TryGetValues(header, out var values) || upstream.Content.Headers.TryGetValues(header, out values))
                {
                    Response.Headers[header] = values.ToArray();
                }
            }

            if (upstream.Content.Headers.ContentLength is { } length)
            {
                Response.ContentLength = length;
            }

            Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
            Response.Headers.CacheControl = "private, max-age=3600";

            if (!HttpMethods.IsHead(Request.Method))
            {
                await upstream.Content.CopyToAsync(Response.Body, ct);
            }
        }
    }
}
