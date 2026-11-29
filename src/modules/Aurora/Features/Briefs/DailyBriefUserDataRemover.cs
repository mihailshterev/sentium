using Microsoft.EntityFrameworkCore;
using Sentium.Aurora.Data;
using Sentium.Identity.Contracts;
using Sentium.Infrastructure.Security;

namespace Sentium.Aurora.Features.Briefs;

internal sealed class DailyBriefUserDataRemover(IServiceScopeFactory scopeFactory) : IUserRemovalObserver
{
    public async Task OnUserRemovedAsync(Guid userId, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemScopeContext>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<AuroraDbContext>();

        await db.DailyBriefs.IgnoreQueryFilters().Where(b => b.UserId == userId).ExecuteDeleteAsync(ct);
    }
}
