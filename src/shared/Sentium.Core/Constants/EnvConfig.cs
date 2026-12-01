namespace Sentium.Core.Constants;

public static class EnvConfig
{
    public static class Keys
    {
        public const string DockerHost = "DOCKER_HOST";

        /// <summary>
        /// Pre-shared key between Sentium.Web and the separate Sentium.Sandbox, sent as the
        /// <c>X-Internal-Token</c> header. Maps to <c>InternalApi:ApiKey</c> in configuration.
        /// </summary>
        public const string InternalApiKey = "InternalApi__ApiKey";

        /// <summary>
        /// The <c>Inference</c> configuration section (Sentium.Infrastructure's <c>InferenceOptions</c>)
        /// plus the RAG embedding model name.
        /// </summary>
        public static class Inference
        {
            public const string ChatEndpoint = "Inference__ChatEndpoint";
            public const string EmbeddingEndpoint = "Inference__EmbeddingEndpoint";
            public const string DefaultModel = "Inference__DefaultModel";
            public const string ApiKey = "Inference__ApiKey";
            public const string EmbeddingModelName = "Rag__EmbeddingModelName";
            public const string ServerApiKey = "LLAMA_API_KEY";
        }

        /// <summary>
        /// The <c>Speech</c> configuration section (Sentium.Infrastructure's <c>SpeechOptions</c>).
        /// </summary>
        public static class Speech
        {
            public const string TranscriptionEndpoint = "Speech__TranscriptionEndpoint";
            public const string SynthesisEndpoint = "Speech__SynthesisEndpoint";
        }

        /// <summary>
        /// Where Sentium.Web finds the backup sidecar (Vigil's <c>BackupMonitorOptions</c>).
        /// </summary>
        public static class Backup
        {
            public const string Endpoint = "Backup__Endpoint";
        }

        /// <summary>
        /// Where Sentium.Web finds kiwix-serve and the library directory (Orbis' <c>OrbisOptions</c>).
        /// </summary>
        public static class Orbis
        {
            public const string KiwixEndpoint = "Orbis__KiwixEndpoint";
            public const string LibraryPath = "Orbis__LibraryPath";
        }

        public static class Frontend
        {
            public const string ApiProxyTarget = "API_PROXY_TARGET";
        }

        /// <summary>
        /// The Sandbox's MCP host (<c>Sandbox:Mcp</c>, Sentium.Sandbox's <c>McpHostOptions</c>): stdio MCP servers in
        /// hardened containers. Arrays are indexed (<c>__0</c>, <c>__1</c>, ...).
        /// </summary>
        public static class SandboxMcp
        {
            public const string Enabled = "Sandbox__Mcp__Enabled";
            public const string AllowedNetwork = "Sandbox__Mcp__AllowedNetworks__0";
        }
    }

    public static class Values
    {
        public const string True = "1";

        public static class DockerSockets
        {
            public const string Windows = "npipe://./pipe/docker_engine";
            public const string LinuxMac = "unix:///var/run/docker.sock";
        }
    }
}
