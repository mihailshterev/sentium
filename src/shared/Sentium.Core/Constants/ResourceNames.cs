namespace Sentium.Core.Constants;

public static class ResourceNames
{
    /// <summary>
    /// llama-server in router mode, serving the chat models.
    /// </summary>
    public const string Llm = "llm";

    /// <summary>
    /// llama-server serving the embedding model.
    /// </summary>
    public const string Embeddings = "embeddings";

    /// <summary>
    /// One-shot container that downloads and verifies the model files.
    /// </summary>
    public const string ModelsInit = "models-init";

    /// <summary>
    /// whisper.cpp server: speech-to-text for push-to-talk.
    /// </summary>
    public const string Whisper = "whisper";

    /// <summary>
    /// Kokoro server: text-to-speech for spoken replies.
    /// </summary>
    public const string Tts = "tts";

    /// <summary>
    /// The backup sidecar: nightly verified backups, status and "back up now".
    /// </summary>
    public const string Backup = "backup";

    /// <summary>
    /// kiwix-serve: serves the Orbis library's ZIM archives on the internal network.
    /// </summary>
    public const string Kiwix = "kiwix";

    public const string Searxng = "searxng";
    public const string Postgres = "postgres";
    public const string SentiumDb = "sentiumdb";
    public const string Storage = "storage";
    public const string WorkspaceBlobs = "workspace-storage";
}
