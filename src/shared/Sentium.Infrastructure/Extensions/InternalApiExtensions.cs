using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Sentium.Core.Constants;
using Sentium.Infrastructure.Security;

namespace Sentium.Infrastructure.Extensions;

public static class InternalApiExtensions
{
    /// <summary>
    /// Registers the <c>InternalApiKey</c> authentication scheme and the <c>SystemCaller</c>
    /// authorization policy so that endpoints decorated with <see cref="AuthorizeSystemAttribute"/>
    /// accept only internal service-to-service calls authenticated via <c>X-Internal-Token</c>.
    /// </summary>
    public static IHostApplicationBuilder AddInternalApiSecurity(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddInternalApiClient();

        builder.Services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, InternalApiKeyAuthenticationHandler>(
                InternalApiKeyDefaults.AuthenticationScheme, _ => { });

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(Policies.SystemCaller, policy =>
                policy.AddAuthenticationSchemes(InternalApiKeyDefaults.AuthenticationScheme)
                      .RequireAuthenticatedUser());

        return builder;
    }

    /// <summary>
    /// Registers a typed client for the Sandbox service: its service-discovery address, the internal API key on every
    /// request, and the long-running pipeline without retries (a sandbox call is never safe to repeat).
    /// </summary>
    public static IHttpClientBuilder AddSandboxHttpClient<TClient, TImplementation>(
        this IServiceCollection services,
        TimeSpan totalTimeout,
        TimeSpan attemptTimeout)
        where TClient : class
        where TImplementation : class, TClient
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddTransient<InternalApiKeyDelegatingHandler>();

        return services.AddHttpClient<TClient, TImplementation>(client =>
            {
                client.BaseAddress = new Uri($"https+http://{ServiceNames.Sandbox}");
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddHttpMessageHandler<InternalApiKeyDelegatingHandler>()
            .AddLongRunningResilienceHandler(totalTimeout, attemptTimeout, retries: 0);
    }

    /// <summary>
    /// Binds the internal API key for <see cref="InternalApiKeyDelegatingHandler"/> on a host that only calls
    /// internal services and accepts no <c>X-Internal-Token</c> calls itself.
    /// </summary>
    public static IHostApplicationBuilder AddInternalApiClient(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.Configure<InternalApiOptions>(
            builder.Configuration.GetSection(InternalApiOptions.SectionName));

        return builder;
    }
}
