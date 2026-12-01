using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Sentium.Core.Constants;
using Testcontainers.PostgreSql;
using Xunit;

namespace Sentium.Tests.Integration.Common;

/// <summary>
/// Boots the whole modular monolith (Sentium.Web) against a real PostgreSQL container; every module
/// migrates its own schema on startup. Background workers are removed.
/// </summary>
public class MonolithWebApplicationFactory : WebApplicationFactory<Sentium.Web.Program>, IAsyncLifetime
{
    /// <summary>
    /// Pre-shared key the out-of-process Sandbox uses to call internal endpoints (Sentinel's evaluate).
    /// </summary>
    public const string InternalApiKey = "integration-test-internal-api-key";

    /// <summary>
    /// A well-formed connection string to an object store that is never reached: the client connects lazily, and
    /// tests that store files replace <see cref="Sentium.Infrastructure.Storage.IObjectStore"/> or the module store.
    /// </summary>
    public const string UnusedObjectStoreConnectionString = "Endpoint=http://127.0.0.1:9;AccessKey=unused;SecretKey=unused";

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();

    /// <summary>
    /// The Testcontainers PostgreSQL connection string (available once the fixture is initialized).
    /// </summary>
    public string DatabaseConnectionString => _dbContainer.GetConnectionString();

    /// <summary>
    /// <see langword="true"/> replaces the default authentication with <see cref="TestAuthHandler"/>, which signs
    /// every request in. Factories that test the real schemes (who gets a 401) turn it off.
    /// </summary>
    protected virtual bool AuthenticateEveryRequest => true;

    public virtual async ValueTask InitializeAsync()
    {
        await _dbContainer.StartAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Development");

        builder.UseSetting($"ConnectionStrings:{ResourceNames.SentiumDb}", _dbContainer.GetConnectionString());

        builder.UseSetting($"ConnectionStrings:{ResourceNames.WorkspaceBlobs}", UnusedObjectStoreConnectionString);
        builder.UseSetting("InternalApi:ApiKey", InternalApiKey);

        // The login and pairing endpoints share one fixed window; the production limit would throttle the tests.
        builder.UseSetting("Identity:AuthRateLimit:PermitLimit", "10000");

        builder.ConfigureTestServices(services =>
        {
            var workersToRemove = services
                .Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType?.Namespace?.StartsWith("Sentium.", StringComparison.Ordinal) == true)
                .ToList();

            foreach (var descriptor in workersToRemove)
            {
                services.Remove(descriptor);
            }

            services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(
                sp => new DisposalTolerantLoggerFactory(ActivatorUtilities.CreateInstance<LoggerFactory>(sp))));

            if (!AuthenticateEveryRequest)
            {
                return;
            }

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.AuthenticationScheme;
                options.DefaultChallengeScheme = TestAuthHandler.AuthenticationScheme;
            })
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, _ => { });
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _dbContainer.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Quartz keeps its logger provider in a process-wide static that points at the logger factory of whichever test
    /// host resolved its scheduler last. Test hosts run in parallel and are disposed independently, and a disposed
    /// <see cref="LoggerFactory"/> throws on <c>CreateLogger</c>, so after disposal this factory hands out
    /// <see cref="NullLogger"/> instead.
    /// </summary>
    private sealed class DisposalTolerantLoggerFactory(LoggerFactory inner) : ILoggerFactory
    {
        private volatile bool _disposed;

        public ILogger CreateLogger(string categoryName)
        {
            if (_disposed)
            {
                return NullLogger.Instance;
            }

            try
            {
                return inner.CreateLogger(categoryName);
            }
            catch (ObjectDisposedException)
            {
                return NullLogger.Instance;
            }
        }

        public void AddProvider(ILoggerProvider provider)
        {
            inner.AddProvider(provider);
        }

        public void Dispose()
        {
            _disposed = true;
            inner.Dispose();
        }
    }
}
