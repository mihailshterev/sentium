namespace Sentium.AppHost.Config;

/// <summary>
/// The pgvector image, by the same digest as docker-compose.yml and the backup image (whose pg_dump must match the
/// server).
/// </summary>
internal static class PostgresConfig
{
    public const string Image = "pgvector/pgvector";
    public const string Tag = "pg18-trixie";
    public const string Digest = "5895949dfcdf308eb0cd31c950c93c14895c77f33fbedfecf1fa511ab1d4bcd2";
}
