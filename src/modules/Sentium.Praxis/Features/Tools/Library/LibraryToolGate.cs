using Sentium.Orbis.Contracts;
using Sentium.Praxis.Contracts;

namespace Sentium.Praxis.Features.Tools.Library;

/// <summary>
/// The library tools are offered only while a Sovereign has the offline library switched on.
/// </summary>
internal sealed class LibraryToolGate(ILibraryAgentAccess library) : IToolResourceGate
{
    public ToolResource Resource => ToolResource.Library;

    public Task<bool> IsOpenAsync(CancellationToken ct) => library.IsEnabledAsync(ct);
}
