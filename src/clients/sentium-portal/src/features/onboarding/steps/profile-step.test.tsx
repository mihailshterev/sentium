import { afterEach, describe, expect, it, vi } from "vitest";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { ProfileStep } from "./profile-step";

const profile = { id: "u1", userName: "ada", firstName: "Ada", lastName: "Lovelace", avatarUrl: null };
const profileHook = { profile, isLoading: false, updateProfile: vi.fn() };
const avatarHook = { uploadAvatar: vi.fn(), removeAvatar: vi.fn(), isUploading: false, isRemoving: false, error: null };

vi.mock("@/features/profile/hooks/useProfile", () => ({ useProfile: () => profileHook }));
vi.mock("@/features/profile/hooks/useAvatar", () => ({ useAvatar: () => avatarHook }));

const DRAFT = "sentium.onboarding.draft.profile";

const renderStep = (onComplete = vi.fn()) =>
  render(<ProfileStep onComplete={onComplete} onSkip={vi.fn()} onBack={null} isSaving={false} />);

afterEach(() => sessionStorage.clear());

describe("ProfileStep", () => {
  it("fills the form from the profile", () => {
    renderStep();

    expect(screen.getByLabelText("First name")).toHaveValue("Ada");
    expect(screen.getByLabelText("Username")).toHaveValue("ada");
  });

  it("keeps an unsaved draft and puts it back on top of the profile", async () => {
    const { unmount } = renderStep();
    const firstName = screen.getByLabelText("First name");
    await userEvent.clear(firstName);
    await userEvent.type(firstName, "Augusta");

    await waitFor(() => expect(sessionStorage.getItem(DRAFT)).toContain("Augusta"));
    unmount();
    renderStep();

    expect(screen.getByLabelText("First name")).toHaveValue("Augusta");
    expect(screen.getByLabelText("Last name")).toHaveValue("Lovelace");
  });

  it("saves, forgets the draft and moves on", async () => {
    const onComplete = vi.fn().mockResolvedValue(undefined);
    profileHook.updateProfile.mockResolvedValue(undefined);
    renderStep(onComplete);

    await userEvent.type(screen.getByLabelText("Last name"), "-Byron");
    await userEvent.click(screen.getByRole("button", { name: "Continue" }));

    await waitFor(() => expect(onComplete).toHaveBeenCalled());
    expect(profileHook.updateProfile).toHaveBeenCalledWith({ firstName: "Ada", lastName: "Lovelace-Byron", userName: "ada" });
    expect(sessionStorage.getItem(DRAFT)).toBeNull();
  });
});
