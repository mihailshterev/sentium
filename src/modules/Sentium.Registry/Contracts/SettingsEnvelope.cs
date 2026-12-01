using System.ComponentModel;
using System.Text.Json;

namespace Sentium.Registry.Contracts;

/// <summary>
/// Immutable (its <see cref="Value"/> is a standalone element, never part of a disposable document), so the in-process
/// HybridCache hands out the cached instance instead of deserializing a copy on every read - settings are read on
/// every agent build and policy check.
/// </summary>
[ImmutableObject(true)]
public sealed record SettingsEnvelope(string Key, JsonElement Value, DateTimeOffset UpdatedAt, string? UpdatedBy);
