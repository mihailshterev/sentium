namespace Sentium.Setup.Configuration;

/// <summary>
/// Which Compose files make up the stack. Written to <c>.env</c> as <c>COMPOSE_FILE</c>, with ":" as the separator
/// on every OS (Compose honours <c>COMPOSE_PATH_SEPARATOR</c>), so day-two commands need no <c>-f</c> flags.
/// </summary>
internal static class ComposePlan
{
    public const string Separator = ":";
    public const string BaseFile = "docker-compose.yml";
    public const string GpuFile = "docker-compose.gpu.yml";
    public const string NoSpeechFile = "docker-compose.no-speech.yml";

    public static IReadOnlyList<string> Files(bool useGpu, bool speechEnabled)
    {
        List<string> files = [BaseFile];
        if (useGpu)
        {
            files.Add(GpuFile);
        }

        if (!speechEnabled)
        {
            files.Add(NoSpeechFile);
        }

        return files;
    }

    public static string ToComposeFile(bool useGpu, bool speechEnabled) => string.Join(Separator, Files(useGpu, speechEnabled));

    /// <summary>
    /// The choices an earlier run of the wizard wrote; a missing value is the plain stack (no GPU, speech on).
    /// </summary>
    public static (bool UseGpu, bool SpeechEnabled) Parse(string? composeFile)
    {
        var files = (composeFile ?? string.Empty).Split([':', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (files.Contains(GpuFile), !files.Contains(NoSpeechFile));
    }
}
