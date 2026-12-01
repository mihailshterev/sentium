using Sentium.Core.Constants;
using Sentium.Registry.Contracts;
using Sentium.Registry.Contracts.Settings;

namespace Sentium.Orbis.Common;

/// <summary>
/// The Sovereign-managed library settings; the defaults when they cannot be read, so maintenance keeps running.
/// </summary>
internal sealed class LibrarySettingsReader(ISettingsService settings, ILogger<LibrarySettingsReader> logger)
{
    public async Task<LibrarySettings> GetAsync(CancellationToken ct = default)
    {
        try
        {
            return await settings.GetValueAsync<LibrarySettings>(SettingsKeys.Library, ct: ct) ?? new LibrarySettings();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not read the library settings; using the defaults");
            return new LibrarySettings();
        }
    }
}
