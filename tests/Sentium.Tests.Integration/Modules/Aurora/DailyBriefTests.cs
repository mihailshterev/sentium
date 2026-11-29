using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sentium.Aurora.Data;
using Sentium.Aurora.Entities;
using Sentium.Aurora.Features.Briefs;
using Sentium.Infrastructure.Realtime;
using Sentium.Infrastructure.Security;
using Sentium.Nuntius.Contracts;
using Sentium.Tests.Integration.Common;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Aurora;

/// <summary>
/// The Daily Brief against a real database: the claim that keeps generations from overlapping, generation through every
/// registered source, and per-user isolation of <c>/api/aurora/brief</c>. The worker is not running in tests, so
/// generations are started directly.
/// </summary>
public sealed class DailyBriefTests(MonolithWebApplicationFactory factory) : IClassFixture<MonolithWebApplicationFactory>
{
    private const string TodayUrl = "/api/aurora/brief/today";
    private const string Summary = "Your backup failed overnight, so check it first.";

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Today_BeforeAnyBrief_IsPending()
    {
        using var client = ClientFor(Guid.NewGuid());

        var brief = await TodayAsync(client);

        Assert.Equal("Pending", brief.GetProperty("state").GetString());
        Assert.Equal(0, brief.GetProperty("sections").GetArrayLength());
        Assert.True(brief.GetProperty("isScheduled").GetBoolean());
    }

    [Fact]
    public async Task ConcurrentClaims_ForOneDay_OnlyOneWins()
    {
        var user = Guid.NewGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ClaimAsync(factory.Services, user, today, DailyBriefTrigger.Scheduled)));

        Assert.Single(claims, claimed => claimed);
    }

    [Fact]
    public async Task AStaleClaim_IsTakenOver_ButALiveOneIsNot()
    {
        var user = Guid.NewGuid();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        Assert.True(await ClaimAsync(factory.Services, user, today, DailyBriefTrigger.Scheduled));
        Assert.False(await ClaimAsync(factory.Services, user, today, DailyBriefTrigger.Manual));

        await using (var scope = SystemScope(factory.Services))
        {
            await scope.ServiceProvider.GetRequiredService<AuroraDbContext>().DailyBriefs
                .Where(b => b.UserId == user)
                .ExecuteUpdateAsync(set => set.SetProperty(b => b.ClaimedAt, b => b.ClaimedAt.AddHours(-1)), Ct);
        }

        Assert.True(await ClaimAsync(factory.Services, user, today, DailyBriefTrigger.Scheduled));
    }

    [Fact]
    public async Task Generate_WritesTheBrief_ForItsOwnerOnly_AndAnnouncesIt()
    {
        var realtime = new RecordingRealtimePublisher();
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IChatClient>(new FixedAnswerChatClient(Summary)));
            services.Replace(ServiceDescriptor.Singleton<IRealtimePublisher>(realtime));
        }));

        var owner = Guid.NewGuid();
        var notifier = host.Services.GetRequiredService<INotifier>();
        await notifier.NotifyAsync(
            NotificationRecipient.User(owner),
            new NotificationMessage(NotificationCategories.SystemBackup, NotificationSeverity.Critical, "Backup failed"),
            Ct);

        await using (var scope = UserScope(host.Services, owner))
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<DailyBriefGenerator>().GenerateAsync(owner, DailyBriefTrigger.Manual, Ct));
        }

        using var ownerClient = host.CreateClient();
        ownerClient.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, owner.ToString());
        var brief = await TodayAsync(ownerClient);

        Assert.Equal("Ready", brief.GetProperty("state").GetString());
        Assert.Equal(Summary, brief.GetProperty("narrative").GetString());
        var inbox = brief.GetProperty("sections").EnumerateArray().Single(s => s.GetProperty("key").GetString() == "inbox");
        Assert.Contains(inbox.GetProperty("items").EnumerateArray(), i => i.GetProperty("text").GetString() == "Backup failed");

        using var otherClient = host.CreateClient();
        otherClient.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, Guid.NewGuid().ToString());
        Assert.Equal("Pending", (await TodayAsync(otherClient)).GetProperty("state").GetString());

        Assert.Equal(2, realtime.Events.Count(e => e.Topic == RealtimeTopics.DailyBrief));
    }

    [Fact]
    public async Task Regenerate_IsAccepted()
    {
        using var client = ClientFor(Guid.NewGuid());

        var response = await client.PostAsync($"{TodayUrl}/regenerate", null, Ct);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private static async Task<bool> ClaimAsync(IServiceProvider services, Guid userId, DateOnly date, DailyBriefTrigger trigger)
    {
        await using var scope = UserScope(services, userId);
        var store = scope.ServiceProvider.GetRequiredService<DailyBriefStore>();
        return await store.TryClaimAsync(userId, date, trigger, replaceReady: trigger == DailyBriefTrigger.Manual, Ct);
    }

    private static AsyncServiceScope UserScope(IServiceProvider services, Guid userId)
    {
        var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemScopeContext>().ActAs(userId);
        return scope;
    }

    private static AsyncServiceScope SystemScope(IServiceProvider services)
    {
        var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemScopeContext>().Activate();
        return scope;
    }

    private static async Task<JsonElement> TodayAsync(HttpClient client) => await client.GetFromJsonAsync<JsonElement>(TodayUrl, WebJson, Ct);

    private HttpClient ClientFor(Guid userId)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId.ToString());
        return client;
    }

    private sealed class FixedAnswerChatClient(string answer) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class RecordingRealtimePublisher : IRealtimePublisher
    {
        public ConcurrentQueue<RealtimeEvent> Events { get; } = new();

        public void Publish(RealtimeEvent evt) => Events.Enqueue(evt);
    }
}
