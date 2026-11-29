using System.Text.Json.Serialization;
using Sentium.Setup.Endpoints;
using Sentium.Setup.Install;

namespace Sentium.Setup;

/// <summary>
/// The installation wizard: a short-lived, localhost-only web app the installer script starts. It writes
/// <c>.env</c> and talks to the script through files; it never touches Docker itself.
/// </summary>
internal static class Program
{
    // Own-origin only, like the portal; React sets style attributes through the CSSOM, which style-src allows.
    private const string ContentSecurityPolicy =
        "default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'";

    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.Configure<SetupOptions>(builder.Configuration.GetSection(SetupOptions.SectionName));
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddProblemDetails();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<SetupWorkspace>();
        builder.Services.AddSingleton<SetupSession>();
        builder.Services.AddSingleton<ReadinessProbe>();
        builder.Services.AddSingleton<SetupService>();

        var app = builder.Build();

        app.UseExceptionHandler();
        app.Use(AddSecurityHeaders);
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapSetupEndpoints();

        await app.RunAsync();
    }

    private static Task AddSecurityHeaders(HttpContext context, RequestDelegate next)
    {
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers.CacheControl = "no-store";
        return next(context);
    }
}
