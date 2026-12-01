using Sentium.Orbis.Common;

namespace Sentium.Orbis.Contracts;

/// <summary>
/// Whether this installation has an offline library. Modules that offer library features (the Praxis tools) check it
/// when they register, so an installation without one never advertises them.
/// </summary>
public static class LibraryAvailability
{
    /// <summary>
    /// The tag of the library's health check (kiwix reachable, books intact, disk space), for Vigil's probe.
    /// </summary>
    public const string HealthCheckTag = "library";

    public static bool IsConfigured(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var options = configuration.GetSection(OrbisOptions.SectionName).Get<OrbisOptions>();
        return options?.IsConfigured == true;
    }
}
