using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Sentium.Orbis.Common;

/// <summary>
/// Answers 409 "switched off" (or "not set up") instead of running the action while the library is unavailable.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
internal sealed class RequiresLibraryAttribute() : TypeFilterAttribute(typeof(LibraryAvailableFilter))
{
    private sealed class LibraryAvailableFilter(LibraryGate gate) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (await gate.IsOnAsync(context.HttpContext.RequestAborted))
            {
                await next();
                return;
            }

            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = gate.IsConfigured ? "The offline library is switched off" : "The offline library is not set up",
                Detail = gate.IsConfigured ? "A Sovereign can switch it on in Settings → Offline library." : null,
            })
            {
                StatusCode = StatusCodes.Status409Conflict,
            };
        }
    }
}
