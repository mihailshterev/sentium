namespace Sentium.Aurora.Common;

internal static class AuroraLimits
{
    public const int NarrativeMax = 2000;
    public const int SectionTitleMax = 80;
    public const int ItemsPerSectionMax = 8;
    public const int ItemTextMax = 200;
    public const int ItemDetailMax = 300;
    public const int LinkMax = 512;

    /// <summary>
    /// How long briefs are kept; the Home card only shows today's.
    /// </summary>
    public const int RetentionDays = 14;

    /// <summary>
    /// A claim older than this is taken to be a crashed generation and may be claimed again.
    /// </summary>
    public static readonly TimeSpan StaleClaimAfter = TimeSpan.FromMinutes(10);

    public static string Truncate(string value, int max) => value.Length <= max ? value : value[..(max - 1)] + "…";
}
