using Sentium.Setup.Configuration;

namespace Sentium.Setup.Endpoints;

internal static class SetupEndpoints
{
    private const string Prefix = "/api/setup";
    private const string CertificateContentType = "application/x-x509-ca-cert";
    private const string CertificateFileName = "sentium-root-ca.crt";

    public static void MapSetupEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost($"{Prefix}/session", StartSession);

        var api = app.MapGroup(Prefix).AddEndpointFilter(RequireSession);
        api.MapGet("/context", (SetupService setup, CancellationToken ct) => setup.GetContextAsync(ct));
        api.MapPost("/apply", Apply);
        api.MapGet("/progress", (SetupService setup, CancellationToken ct) => setup.GetProgressAsync(ct));
        api.MapGet("/root-ca", DownloadRootCa);
        api.MapPost("/finish", Finish);
    }

    private static IResult StartSession(SessionRequest request, SetupSession session, HttpResponse response)
    {
        if (!session.IsValidToken(request?.Token))
        {
            return Results.Unauthorized();
        }

        session.Start(response);
        return Results.NoContent();
    }

    private static async ValueTask<object?> RequireSession(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var session = context.HttpContext.RequestServices.GetRequiredService<SetupSession>();
        return session.IsSignedIn(context.HttpContext.Request) ? await next(context) : Results.Unauthorized();
    }

    private static async Task<IResult> Apply(SetupConfig config, SetupService setup, CancellationToken ct)
    {
        var outcome = await setup.ApplyAsync(config, ct);
        if (outcome.Busy)
        {
            return Results.Problem(detail: "An installation is still running; wait for it to finish.", statusCode: StatusCodes.Status409Conflict);
        }

        return outcome.Errors is not null ? Results.ValidationProblem(outcome.Errors) : Results.Ok(new { outcome.Id });
    }

    private static async Task<IResult> DownloadRootCa(SetupService setup, CancellationToken ct)
    {
        var pem = await setup.GetRootCaAsync(ct);
        return pem is null
            ? Results.NotFound()
            : Results.File(System.Text.Encoding.ASCII.GetBytes(pem), CertificateContentType, CertificateFileName);
    }

    private static async Task<IResult> Finish(SetupService setup, CancellationToken ct)
    {
        await setup.FinishAsync(ct);
        return Results.NoContent();
    }
}
