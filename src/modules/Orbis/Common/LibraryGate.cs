using Microsoft.Extensions.Options;

namespace Sentium.Orbis.Common;

/// <summary>
/// Whether the library is usable right now: set up in this installation and switched on by a Sovereign. Every page,
/// tool and background worker asks before it does anything.
/// </summary>
internal sealed class LibraryGate(IOptions<OrbisOptions> options, LibrarySettingsReader settings)
{
    public bool IsConfigured => options.Value.IsConfigured;

    public async Task<bool> IsOnAsync(CancellationToken ct = default)
        => IsConfigured && (await settings.GetAsync(ct)).Enabled;
}
