using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Sentium.Aurora.Common;
using Sentium.Aurora.Contracts;
using Sentium.Aurora.Features.Briefs;
using Sentium.Tests.Unit.Modules.Praxis.Support;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Aurora;

public sealed class DailyBriefNarratorTests
{
    private static readonly DailyBriefContext Context = new(
        Guid.NewGuid(),
        new DateOnly(2026, 11, 29),
        TimeZoneInfo.Utc,
        new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero));

    private static readonly IReadOnlyList<DailyBriefSection> Sections =
    [
        new("timeline", "Today", [new DailyBriefItem("Dentist", Detail: "09:30")]),
        new("inbox", "Inbox", [new DailyBriefItem("Backup failed", DailyBriefTone.Critical)]),
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NoSections_SkipsTheModel()
    {
        using var chat = new RecordingChatClient();

        var narrative = await Narrator(chat).WriteAsync([], Context, Ct);

        Assert.Equal(DailyBriefNarrator.NothingToReport, narrative);
        Assert.Empty(chat.Requests);
    }

    [Fact]
    public async Task SendsTheFacts_AndReturnsTheCleanedSummary()
    {
        using var chat = new RecordingChatClient();
        chat.Script(new ChatResponse(new ChatMessage(ChatRole.Assistant, "**Brief:** Your backup failed.\n\n\n\nThen the dentist at 09:30.")));

        var narrative = await Narrator(chat).WriteAsync(Sections, Context, Ct);

        Assert.Equal("Your backup failed.\n\nThen the dentist at 09:30.", narrative);
        var request = Assert.Single(chat.Requests);
        var prompt = request.Messages[^1].Text;
        Assert.Contains("- Dentist (09:30)", prompt, StringComparison.Ordinal);
        Assert.Contains("- Backup failed [CRITICAL]", prompt, StringComparison.Ordinal);

        // A reasoning model spends most of the cap thinking; a few hundred tokens leaves no room for the answer.
        Assert.True(request.Options?.MaxOutputTokens >= 2048);
    }

    [Fact]
    public async Task AFailingModel_GivesNoSummary()
    {
        var chat = Substitute.For<IChatClient>();
        chat.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("connection refused"));

        Assert.Null(await Narrator(chat).WriteAsync(Sections, Context, Ct));
    }

    [Fact]
    public async Task AnEmptyAnswer_GivesNoSummary()
    {
        using var chat = new RecordingChatClient();
        chat.Script(new ChatResponse(new ChatMessage(ChatRole.Assistant, "  Brief:  ")));

        Assert.Null(await Narrator(chat).WriteAsync(Sections, Context, Ct));
    }

    [Fact]
    public void Sanitize_ClampsLongAnswersAtASentence()
    {
        var sentence = new string('a', 99) + ". ";
        var raw = string.Concat(Enumerable.Repeat(sentence, 40));

        var cleaned = DailyBriefNarrator.Sanitize(raw)!;

        Assert.True(cleaned.Length <= AuroraLimits.NarrativeMax);
        Assert.EndsWith(".", cleaned, StringComparison.Ordinal);
    }

    private static DailyBriefNarrator Narrator(IChatClient chat) => new(chat, NullLogger<DailyBriefNarrator>.Instance);
}
