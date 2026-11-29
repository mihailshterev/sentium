using System.Globalization;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Sentium.Setup.Configuration;
using Sentium.Setup.Env;
using Sentium.Setup.Install;

namespace Sentium.Setup.Endpoints;

internal sealed class SetupService(SetupWorkspace workspace, ReadinessProbe readiness, TimeProvider time)
{
    private const int LogLines = 80;
    private const int ModelsLogLines = 6;
    private const string FallbackModel = "gemma-4-e4b";
    private const string BackupSuffixFormat = "yyyyMMdd-HHmmss";

    public async Task<SetupContext> GetContextAsync(CancellationToken ct)
    {
        var existingText = await workspace.ReadTextAsync(workspace.EnvPath, ct);
        var env = EnvFile.Parse(existingText ?? await workspace.ReadTextAsync(workspace.TemplatePath, ct) ?? string.Empty);
        var models = await ReadModelsAsync(ct);
        var install = await workspace.ReadJsonAsync<InstallStatus>(workspace.InstallStatus, ct);

        return new SetupContext(
            Reconfigure: existingText is not null,
            HostFacts: await workspace.ReadJsonAsync<HostFacts>(workspace.HostFacts, ct),
            Config: SetupConfigMapper.FromEnv(env, models.FirstOrDefault() ?? FallbackModel),
            Models: models,
            KeptSecrets: existingText is null ? [] : Secrets.ExistingIn(env),
            InstallRunning: install?.IsRunning == true);
    }

    /// <summary>
    /// Writes <c>.env</c> from the answers and asks the script to start the stack.
    /// </summary>
    public async Task<ApplyOutcome> ApplyAsync(SetupConfig config, CancellationToken ct)
    {
        var install = await workspace.ReadJsonAsync<InstallStatus>(workspace.InstallStatus, ct);
        if (install?.IsRunning == true)
        {
            return ApplyOutcome.StillRunning;
        }

        var errors = SetupConfigValidator.Validate(config, await ReadModelsAsync(ct));
        if (errors.Count > 0)
        {
            return ApplyOutcome.Invalid(errors);
        }

        var template = await workspace.ReadTextAsync(workspace.TemplatePath, ct)
            ?? throw new InvalidOperationException($"{SetupWorkspace.TemplateFileName} is missing from the install directory.");
        var existingText = await workspace.ReadTextAsync(workspace.EnvPath, ct);
        var existing = EnvFile.Parse(existingText ?? string.Empty);

        var values = SetupConfigMapper.ToEnv(config);
        foreach (var (key, value) in Secrets.Resolve(existing, out _))
        {
            values[key] = value;
        }

        if (existingText is not null)
        {
            var stamp = time.GetUtcNow().ToString(BackupSuffixFormat, CultureInfo.InvariantCulture);
            await SetupWorkspace.WriteAtomicallyAsync($"{workspace.EnvPath}.bak-{stamp}", existingText, ct);
        }

        await SetupWorkspace.WriteAtomicallyAsync(workspace.EnvPath, EnvFile.Render(template, existing, values), ct);

        var request = new ApplyRequest(Guid.NewGuid().ToString("N"), time.GetUtcNow());
        await SetupWorkspace.WriteAtomicallyAsync(workspace.ApplyRequest, JsonSerializer.Serialize(request, SetupWorkspace.Json), ct);
        return ApplyOutcome.Requested(request.Id);
    }

    public async Task<SetupProgress> GetProgressAsync(CancellationToken ct)
    {
        var request = await workspace.ReadJsonAsync<ApplyRequest>(workspace.ApplyRequest, ct);
        var install = await workspace.ReadJsonAsync<InstallStatus>(workspace.InstallStatus, ct);
        using var root = RootCertificate.FromPem(await workspace.ReadTextAsync(workspace.RootCa, ct));

        return new SetupProgress(
            Pending: request is not null && request.Id != install?.Id,
            Install: install,
            Log: await workspace.TailAsync(workspace.ComposeLog, LogLines, ct),
            ModelsLog: await workspace.TailAsync(workspace.ModelsLog, ModelsLogLines, ct),
            Services: ComposeServiceStatus.Parse(await workspace.ReadTextAsync(workspace.Services, ct)),
            RootCaFingerprint: root is null ? null : RootCertificate.Fingerprint(root),
            Readiness: install is { IsSucceeded: true } ? await CheckReadinessAsync(root, ct) : null,
            Finished: File.Exists(workspace.Finished));
    }

    public async Task<string?> GetRootCaAsync(CancellationToken ct) => await workspace.ReadTextAsync(workspace.RootCa, ct);

    /// <summary>
    /// Tells the script the user is done: it stops this container and prints the summary.
    /// </summary>
    public Task FinishAsync(CancellationToken ct)
    {
        return SetupWorkspace.WriteAtomicallyAsync(workspace.Finished, time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture), ct);
    }

    private async Task<Readiness> CheckReadinessAsync(X509Certificate2? root, CancellationToken ct)
    {
        var env = EnvFile.Parse(await workspace.ReadTextAsync(workspace.EnvPath, ct) ?? string.Empty);
        var config = SetupConfigMapper.FromEnv(env, FallbackModel);
        var hostname = config.Hostnames.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)[0];
        return await readiness.CheckAsync(hostname, config.HttpsPort, root, ct);
    }

    private async Task<IReadOnlyList<string>> ReadModelsAsync(CancellationToken ct)
    {
        return ModelCatalog.Parse(await workspace.ReadTextAsync(workspace.ModelPresets, ct));
    }
}
