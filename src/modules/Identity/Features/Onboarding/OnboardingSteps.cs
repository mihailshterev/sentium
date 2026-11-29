using Sentium.Identity.Entities;

namespace Sentium.Identity.Features.Onboarding;

/// <summary>
/// The welcome flow's step ids, shared with the portal, and the order each flow walks them in.
/// </summary>
internal static class OnboardingSteps
{
    public const string Account = "account";
    public const string Profile = "profile";
    public const string Household = "household";
    public const string Ai = "ai";
    public const string Personal = "personal";
    public const string Devices = "devices";
    public const string Tour = "tour";

    private static readonly string[] SovereignSteps = [Account, Profile, Household, Ai, Devices, Tour];
    private static readonly string[] MemberSteps = [Profile, Personal, Devices, Tour];

    public static IReadOnlyList<string> For(OnboardingFlow flow)
    {
        return flow == OnboardingFlow.Sovereign ? SovereignSteps : MemberSteps;
    }

    /// <summary>
    /// Claiming the installation is done by registering; every other step may be skipped.
    /// </summary>
    public static bool IsRequired(string step) => step == Account;
}
