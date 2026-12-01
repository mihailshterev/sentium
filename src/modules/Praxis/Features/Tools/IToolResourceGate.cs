using Sentium.Praxis.Contracts;

namespace Sentium.Praxis.Features.Tools;

/// <summary>
/// Lets a feature that can be switched off at runtime withdraw its tools: while the gate is closed, no agent is offered
/// the tools classified with <see cref="Resource"/>, so a model never wastes a call on something that is off.
/// </summary>
internal interface IToolResourceGate
{
    ToolResource Resource { get; }

    Task<bool> IsOpenAsync(CancellationToken ct);
}
