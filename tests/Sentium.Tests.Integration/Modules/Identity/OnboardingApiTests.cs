using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Sentium.Identity.Entities;
using Sentium.Identity.Features.Account;
using Sentium.Identity.Features.Onboarding;
using Sentium.Tests.Integration.Common;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Identity;

/// <summary>
/// On a fresh database the first account walks the Sovereign welcome flow: progress is stored per user, a stale
/// version conflicts, repeating an outcome is safe, and the flow can be finished early and restarted.
/// </summary>
public sealed class OnboardingApiTests(RealAuthWebApplicationFactory factory) : IClassFixture<RealAuthWebApplicationFactory>
{
    private const string Route = "/api/identity/onboarding";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SovereignFlow_AdvancesConflictsFinishesAndRestarts()
    {
        // HTTPS: the auth cookie is Secure, so a plain-HTTP client would not send it back.
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var register = await client.PostAsJsonAsync(
            "/api/identity/account/register",
            new RegisterRequest("founder", "correct-horse-1", "Ada", "Lovelace"),
            Ct);
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var start = await GetAsync(client);
        Assert.Equal(OnboardingFlow.Sovereign, start.Flow);
        Assert.Equal(OnboardingSteps.Profile, start.CurrentStep);

        var afterProfile = await StepAsync(client, OnboardingSteps.Profile, OnboardingStepOutcome.Completed, start.Version);
        Assert.Equal(HttpStatusCode.OK, afterProfile.StatusCode);
        var advanced = await ReadAsync(afterProfile);
        Assert.Equal(OnboardingSteps.Household, advanced.CurrentStep);

        // A retry of the same outcome with the old version still succeeds: the response may have been lost.
        var retried = await StepAsync(client, OnboardingSteps.Profile, OnboardingStepOutcome.Completed, start.Version);
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);

        var stale = await StepAsync(client, OnboardingSteps.Household, OnboardingStepOutcome.Skipped, start.Version);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(advanced.Version, (await ReadAsync(stale)).Version);

        var skipAccount = await StepAsync(client, OnboardingSteps.Account, OnboardingStepOutcome.Skipped, advanced.Version);
        Assert.Equal(HttpStatusCode.BadRequest, skipAccount.StatusCode);

        var finish = await client.PostAsJsonAsync($"{Route}/finish", new FinishOnboardingRequest(advanced.Version), Ct);
        Assert.Equal(HttpStatusCode.OK, finish.StatusCode);
        Assert.True((await GetAsync(client)).IsComplete);

        var restart = await client.PostAsync($"{Route}/restart", null, Ct);
        Assert.Equal(HttpStatusCode.OK, restart.StatusCode);
        var restarted = await GetAsync(client);
        Assert.False(restarted.IsComplete);
        Assert.Equal(OnboardingSteps.Profile, restarted.CurrentStep);
    }

    [Fact]
    public async Task Anonymous_IsRejected()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(Route, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Task<HttpResponseMessage> StepAsync(HttpClient client, string step, OnboardingStepOutcome outcome, uint version)
    {
        return client.PostAsJsonAsync($"{Route}/steps/{step}", new CompleteOnboardingStepRequest(outcome, version), Ct);
    }

    private static async Task<OnboardingStateDto> GetAsync(HttpClient client)
    {
        return (await client.GetFromJsonAsync<OnboardingStateDto>(Route, Ct))!;
    }

    private static async Task<OnboardingStateDto> ReadAsync(HttpResponseMessage response)
    {
        return (await response.Content.ReadFromJsonAsync<OnboardingStateDto>(Ct))!;
    }
}
