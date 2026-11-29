namespace Sentium.Setup.Install;

/// <summary>
/// Asks the script to (re)start the stack with the <c>.env</c> just written (<c>.setup/apply.json</c>).
/// </summary>
internal sealed record ApplyRequest(string Id, DateTimeOffset RequestedAt);
