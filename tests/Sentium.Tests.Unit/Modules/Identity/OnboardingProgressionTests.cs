using Sentium.Identity.Entities;
using Sentium.Identity.Features.Onboarding;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Identity;

public sealed class OnboardingProgressionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Start_Sovereign_HasClaimedTheAccountAndContinuesAtProfile()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Sovereign, Now);

        var state = OnboardingProgression.ToState(progress);

        Assert.Equal(OnboardingSteps.Profile, state.CurrentStep);
        Assert.False(state.IsComplete);
        Assert.Equal(OnboardingStepStatus.Completed, state.Steps[0].Status);
        Assert.True(state.Steps[0].IsRequired);
        Assert.Equal(
            [OnboardingSteps.Account, OnboardingSteps.Profile, OnboardingSteps.Household, OnboardingSteps.Ai, OnboardingSteps.Devices, OnboardingSteps.Tour],
            state.Steps.Select(s => s.Id));
    }

    [Fact]
    public void Start_Member_BeginsAtProfileWithoutHouseholdSteps()
    {
        var state = OnboardingProgression.ToState(OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Member, Now));

        Assert.Equal(OnboardingSteps.Profile, state.CurrentStep);
        Assert.DoesNotContain(state.Steps, s => s.Id is OnboardingSteps.Household or OnboardingSteps.Ai or OnboardingSteps.Account);
    }

    [Fact]
    public void Apply_SkippedStep_MovesToTheNextOne()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Member, Now);

        OnboardingProgression.Apply(progress, OnboardingSteps.Profile, OnboardingStepOutcome.Skipped, Now);

        var state = OnboardingProgression.ToState(progress);
        Assert.Equal(OnboardingSteps.Personal, state.CurrentStep);
        Assert.Equal(OnboardingStepStatus.Skipped, state.Steps[0].Status);
        Assert.Equal(OnboardingStepStatus.Current, state.Steps[1].Status);
        Assert.Equal(OnboardingStepStatus.Pending, state.Steps[2].Status);
    }

    [Fact]
    public void Apply_CompletingASkippedStepLater_ReplacesTheSkip()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Member, Now);
        OnboardingProgression.Apply(progress, OnboardingSteps.Profile, OnboardingStepOutcome.Skipped, Now);

        OnboardingProgression.Apply(progress, OnboardingSteps.Profile, OnboardingStepOutcome.Completed, Now);

        Assert.Contains(OnboardingSteps.Profile, progress.CompletedSteps);
        Assert.DoesNotContain(OnboardingSteps.Profile, progress.SkippedSteps);
        Assert.Equal(OnboardingSteps.Personal, OnboardingProgression.CurrentStep(progress));
    }

    [Fact]
    public void Apply_LastStep_CompletesTheFlow()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Member, Now);

        foreach (var step in OnboardingSteps.For(OnboardingFlow.Member))
        {
            Assert.Null(OnboardingProgression.Validate(progress, step, OnboardingStepOutcome.Completed));
            OnboardingProgression.Apply(progress, step, OnboardingStepOutcome.Completed, Now);
        }

        var state = OnboardingProgression.ToState(progress);
        Assert.True(state.IsComplete);
        Assert.Null(state.CurrentStep);
        Assert.Equal(Now, progress.CompletedAt);
    }

    [Fact]
    public void Validate_StepAheadOfTheCurrentOne_IsRefused()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Sovereign, Now);

        Assert.NotNull(OnboardingProgression.Validate(progress, OnboardingSteps.Devices, OnboardingStepOutcome.Completed));
    }

    [Fact]
    public void Validate_FinishedStep_MayBeRevisited()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Sovereign, Now);
        OnboardingProgression.Apply(progress, OnboardingSteps.Profile, OnboardingStepOutcome.Completed, Now);

        Assert.Null(OnboardingProgression.Validate(progress, OnboardingSteps.Profile, OnboardingStepOutcome.Skipped));
    }

    [Fact]
    public void Validate_SkippingTheAccountStep_IsRefused()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Sovereign, Now);

        Assert.NotNull(OnboardingProgression.Validate(progress, OnboardingSteps.Account, OnboardingStepOutcome.Skipped));
    }

    [Fact]
    public void Validate_StepOfAnotherFlow_IsRefused()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Member, Now);

        Assert.NotNull(OnboardingProgression.Validate(progress, OnboardingSteps.Household, OnboardingStepOutcome.Completed));
        Assert.NotNull(OnboardingProgression.Validate(progress, "unknown", OnboardingStepOutcome.Completed));
    }

    [Fact]
    public void AlreadyHas_RepeatedOutcome_IsDetected()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Sovereign, Now);

        Assert.True(OnboardingProgression.AlreadyHas(progress, OnboardingSteps.Account, OnboardingStepOutcome.Completed));
        Assert.False(OnboardingProgression.AlreadyHas(progress, OnboardingSteps.Profile, OnboardingStepOutcome.Completed));
    }

    [Fact]
    public void Finish_SkipsEveryUnfinishedStepAndKeepsTheFinishedOnes()
    {
        var progress = OnboardingProgression.Start(Guid.NewGuid(), OnboardingFlow.Sovereign, Now);
        OnboardingProgression.Apply(progress, OnboardingSteps.Profile, OnboardingStepOutcome.Completed, Now);

        OnboardingProgression.Finish(progress, Now);

        var state = OnboardingProgression.ToState(progress);
        Assert.True(state.IsComplete);
        Assert.Equal([OnboardingSteps.Account, OnboardingSteps.Profile], progress.CompletedSteps);
        Assert.Equal([OnboardingSteps.Household, OnboardingSteps.Ai, OnboardingSteps.Devices, OnboardingSteps.Tour], progress.SkippedSteps);
    }
}
