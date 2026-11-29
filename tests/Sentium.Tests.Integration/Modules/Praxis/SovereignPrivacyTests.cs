using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Sentium.Infrastructure.Security;
using Sentium.Praxis.Data;
using Sentium.Praxis.Entities;
using Sentium.Praxis.Features.CodeExecution;
using Sentium.Praxis.Features.Files;
using Sentium.Praxis.Features.Workspaces;
using Sentium.Tests.Integration.Common;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Praxis;

/// <summary>
/// A member's personal content stays theirs: a Sovereign administers the household, but cannot read another user's
/// workspaces, files, workflow runs, sandbox history or private learnings. Work that acts for nobody stays visible.
/// </summary>
public sealed class SovereignPrivacyTests(MonolithWebApplicationFactory factory) : IClassFixture<MonolithWebApplicationFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ASovereign_CannotSeeAMembersWorkspaceOrFiles()
    {
        var member = Guid.NewGuid();
        using var memberClient = ClientFor(member);
        using var sovereign = factory.CreateClient();
        var created = await memberClient.PostAsJsonAsync("/api/praxis/workspaces", new CreateWorkspaceRequest($"Private-{Guid.NewGuid()}", null), Ct);
        var workspace = (await created.Content.ReadFromJsonAsync<WorkspaceDto>(Ct))!;
        var fileId = await SeedAsync(db => db.ProjectFiles.Add(new ProjectFile
        {
            Id = Guid.NewGuid(),
            UserId = member,
            WorkspaceId = workspace.Id,
            FileName = "payslip.pdf",
            BlobName = Guid.NewGuid(),
            Extension = ".pdf",
            SizeBytes = 1,
            ProcessingStatus = FileProcessingStatus.Completed,
            CreatedAt = DateTime.UtcNow,
        }).Entity.Id);

        Assert.DoesNotContain(workspace.Id.ToString(), await sovereign.GetStringAsync("/api/praxis/workspaces", Ct), StringComparison.Ordinal);
        Assert.DoesNotContain(fileId.ToString(), await sovereign.GetStringAsync("/api/praxis/workspaces/files", Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await sovereign.GetAsync($"/api/praxis/workspaces/{workspace.Id}", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sovereign.GetAsync($"/api/praxis/workspaces/files/{fileId}/content", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sovereign.DeleteAsync($"/api/praxis/workspaces/files/{fileId}", Ct)).StatusCode);
        Assert.Contains(fileId.ToString(), await memberClient.GetStringAsync("/api/praxis/workspaces/files", Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASovereign_SeesOnlyWorkflowRunsThatActForNobody()
    {
        using var sovereign = factory.CreateClient();
        var membersRun = await SeedRunAsync(Guid.NewGuid());
        var systemRun = await SeedRunAsync(userId: null);

        var runs = await sovereign.GetStringAsync("/api/praxis/workflows/runs?pageSize=100", Ct);

        Assert.DoesNotContain(membersRun.ToString(), runs, StringComparison.Ordinal);
        Assert.Contains(systemRun.ToString(), runs, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await sovereign.GetAsync($"/api/praxis/workflows/runs/{membersRun}", Ct)).StatusCode);
    }

    [Fact]
    public async Task ASovereign_CannotSeeAMembersSandboxRun()
    {
        using var sovereign = factory.CreateClient();
        var jobId = await SeedAsync(db => db.ExecutionLogs.Add(new ExecutionLogEntry
        {
            JobId = Guid.NewGuid(),
            ExecutedAt = DateTimeOffset.UtcNow,
            AgentId = "privacy-test",
            UserId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid().ToString(),
            Language = ExecutionLanguage.Python,
            Code = "print('secret')",
            Succeeded = true,
            ExitCode = 0,
            Output = "secret",
            Error = string.Empty,
            TimedOut = false,
            PolicyDenied = false,
            SentinelAuditId = Guid.NewGuid(),
            DurationMs = 1,
        }).Entity.JobId);

        Assert.DoesNotContain(jobId.ToString(), await sovereign.GetStringAsync("/api/sandbox/executions?pageSize=100", Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await sovereign.GetAsync($"/api/sandbox/executions/{jobId}", Ct)).StatusCode);
    }

    [Fact]
    public async Task ASovereign_CannotSeeAMembersPrivateLearning()
    {
        using var sovereign = factory.CreateClient();
        var learningId = await SeedAsync(db => db.AgentLearnings.Add(new AgentLearning
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            AgentName = "privacy-test",
            Content = "The user's sister is called Elena.",
            IsIngested = true,
        }).Entity.Id);

        Assert.DoesNotContain(learningId.ToString(), await sovereign.GetStringAsync("/api/praxis/agent-learnings?pageSize=100", Ct), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await sovereign.DeleteAsync($"/api/praxis/agent-learnings/{learningId}", Ct)).StatusCode);
    }

    private HttpClient ClientFor(Guid userId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId.ToString());
        return client;
    }

    private Task<Guid> SeedRunAsync(Guid? userId)
    {
        return SeedAsync(db => db.WorkflowRuns.Add(new WorkflowRun
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TriggerType = "privacy-test",
            TriggerPayload = "private prompt",
            Explanation = string.Empty,
            Risk = string.Empty,
            Recommendation = string.Empty,
            StartedAt = DateTime.UtcNow,
            CompletedAt = DateTime.UtcNow,
        }).Entity.Id);
    }

    private async Task<Guid> SeedAsync(Func<PraxisDbContext, Guid> add)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemScopeContext>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<PraxisDbContext>();
        var id = add(db);
        await db.SaveChangesAsync(Ct);
        return id;
    }
}
