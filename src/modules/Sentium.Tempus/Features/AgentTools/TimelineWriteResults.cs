using Sentium.Core.Results;
using Sentium.Praxis.Contracts;

namespace Sentium.Tempus.Features.AgentTools;

internal static class TimelineWriteResults
{
    public static string Describe<T>(Result<T> result)
    {
        return result.Status switch
        {
            ResultStatus.NotFound => $"Error: {result.Error ?? "Not found."} Use {ToolNames.ListTimelineTasks} to find task ids.",
            ResultStatus.Conflict => $"Error: {result.Error}",
            _ => $"Error: {result.Error ?? "The request was invalid."}"
        };
    }
}
