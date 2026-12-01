using Microsoft.Extensions.Options;
using Sentium.Praxis.Features.Assistant;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Praxis.Assistant;

public sealed class AssistantTurnRegistryTests
{
    private const string TurnId = "turn-1";
    private const int MaxTurnsPerUser = 2;

    private readonly AssistantTurnRegistry _sut = new(Options.Create(new AssistantOptions { MaxActiveTurnsPerUser = MaxTurnsPerUser }));
    private readonly Guid _owner = Guid.NewGuid();

    [Fact]
    public void CancelOwned_ByTheOwner_FiresTheStopToken()
    {
        _sut.TryTrack(TurnId, _owner, null);
        var stop = _sut.StopToken(TurnId);

        Assert.True(_sut.CancelOwned(TurnId, _owner));
        Assert.True(stop.IsCancellationRequested);
    }

    [Fact]
    public void CancelOwned_BySomeoneElse_LeavesTheTurnRunning()
    {
        _sut.TryTrack(TurnId, _owner, null);

        Assert.False(_sut.CancelOwned(TurnId, Guid.NewGuid()));
        Assert.False(_sut.StopToken(TurnId).IsCancellationRequested);
    }

    [Fact]
    public void ReleasedTurn_CanNoLongerBeStopped()
    {
        _sut.TryTrack(TurnId, _owner, null);
        _sut.Release(TurnId);

        Assert.False(_sut.CancelOwned(TurnId, _owner));
        Assert.Equal(CancellationToken.None, _sut.StopToken(TurnId));
    }

    [Fact]
    public void SecondTurnInABusyConversation_IsRefused_WithTheRunningTurn()
    {
        var conversation = Guid.NewGuid();
        _sut.TryTrack(TurnId, _owner, conversation);

        var admission = _sut.TryTrack("turn-2", _owner, conversation);

        Assert.Equal(TurnAdmissionResult.ConversationBusy, admission.Result);
        Assert.Equal(TurnId, admission.RunningTurnId);
    }

    [Fact]
    public void Conversation_TakesANewTurn_OnceTheLastOneIsReleased()
    {
        var conversation = Guid.NewGuid();
        _sut.TryTrack(TurnId, _owner, conversation);
        _sut.Release(TurnId);

        Assert.Equal(TurnAdmissionResult.Accepted, _sut.TryTrack("turn-2", _owner, conversation).Result);
    }

    [Fact]
    public void User_AtTheCap_IsRefused_AndOtherUsersAreNot()
    {
        for (var i = 0; i < MaxTurnsPerUser; i++)
        {
            Assert.Equal(TurnAdmissionResult.Accepted, _sut.TryTrack($"turn-{i}", _owner, null).Result);
        }

        Assert.Equal(TurnAdmissionResult.TooManyTurns, _sut.TryTrack("one-more", _owner, null).Result);
        Assert.Equal(TurnAdmissionResult.Accepted, _sut.TryTrack("someone-else", Guid.NewGuid(), null).Result);

        _sut.Release("turn-0");
        Assert.Equal(TurnAdmissionResult.Accepted, _sut.TryTrack("one-more", _owner, null).Result);
    }

    [Fact]
    public void ResumedTurn_IsAlwaysAdmitted()
    {
        var conversation = Guid.NewGuid();
        _sut.TryTrack(TurnId, _owner, conversation);
        _sut.TryTrack("turn-2", _owner, null);

        Assert.Equal(TurnAdmissionResult.Accepted, _sut.TryTrack("resume", _owner, conversation, isResume: true).Result);
    }
}
