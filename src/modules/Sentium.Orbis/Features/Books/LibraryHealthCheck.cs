using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Kiwix;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// The library's health for Vigil: kiwix-serve answering, the library folder writable with room to spare, and no book
/// missing or damaged. Registered with a Degraded failure status, so a library problem shows in Vigil without making
/// Sentium.Web itself unhealthy.
/// </summary>
internal sealed class LibraryHealthCheck(
    KiwixClient kiwix,
    OrbisDbContext db,
    LibraryGate gate,
    IOptions<OrbisOptions> options) : IHealthCheck
{
    public const string Name = "library";

    /// <summary>
    /// Below this, a full Wikipedia update could not be downloaded beside the current build.
    /// </summary>
    private const long LowDiskBytes = 20L * 1024 * 1024 * 1024;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!await gate.IsOnAsync(cancellationToken))
        {
            return HealthCheckResult.Healthy("Switched off by a Sovereign.");
        }

        var problems = new List<string>();

        if (!await kiwix.IsReachableAsync(cancellationToken))
        {
            problems.Add("kiwix-serve is not answering (search and the reader are down)");
        }

        var paths = new OrbisPaths(options.Value.LibraryPath);
        if (!IsWritable(paths.Books))
        {
            problems.Add($"the library folder {paths.Books} is not writable");
        }

        var free = FreeBytes(paths.Root);
        if (free is < LowDiskBytes)
        {
            problems.Add($"only {free.Value / (1024 * 1024 * 1024)} GB free on the library disk");
        }

        var broken = await db.Books.AsNoTracking()
            .Where(b => b.Status == BookStatus.Missing || b.Status == BookStatus.Corrupt)
            .Select(b => b.FileName)
            .ToListAsync(cancellationToken);
        if (broken.Count > 0)
        {
            problems.Add($"{broken.Count} book(s) missing or damaged: {string.Join(", ", broken.Take(3))}");
        }

        var active = await db.Books.CountAsync(b => b.Status == BookStatus.Active, cancellationToken);
        var summary = $"{active} book(s) served";

        return problems.Count == 0
            ? HealthCheckResult.Healthy(summary)
            : new HealthCheckResult(context?.Registration.FailureStatus ?? HealthStatus.Degraded, $"{summary}; {string.Join("; ", problems)}.");
    }

    private static bool IsWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $".write-check-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static long? FreeBytes(string folder)
    {
        try
        {
            return new DriveInfo(Path.GetFullPath(folder)).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
