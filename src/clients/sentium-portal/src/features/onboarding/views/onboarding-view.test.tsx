import { describe, expect, it, vi, beforeEach } from "vitest";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { MemoryRouter, Route, Routes } from "react-router";
import type { OnboardingState, OnboardingStepId, OnboardingStepStatus } from "../types/onboarding";
import type { StepProps } from "../steps/step-props";

const hooks = vi.hoisted(() => ({
  state: { data: undefined as OnboardingState | undefined, isPending: false, isError: false },
  completeStep: vi.fn(),
  finish: vi.fn(),
}));

vi.mock("../hooks/useOnboarding", () => ({
  useOnboardingState: () => hooks.state,
  useOnboardingActions: () => ({
    completeStep: hooks.completeStep,
    finish: hooks.finish,
    restart: vi.fn(),
    isSaving: false,
    isRestarting: false,
    error: null,
    conflict: false,
    dismissConflict: vi.fn(),
  }),
}));

vi.mock("@/shared/realtime", () => ({ useRealtimeConnection: () => undefined }));

function fakeStep(name: string) {
  return {
    [`${name}Step`]: ({ onComplete, onSkip, onBack }: StepProps) => (
      <div>
        <p>{name} body</p>
        <button onClick={() => void onComplete()}>Continue</button>
        <button onClick={() => void onSkip()}>Skip</button>
        {onBack && <button onClick={onBack}>Back</button>}
      </div>
    ),
  };
}

vi.mock("../steps/profile-step", () => fakeStep("Profile"));
vi.mock("../steps/household-step", () => fakeStep("Household"));
vi.mock("../steps/personal-step", () => fakeStep("Personal"));
vi.mock("../steps/ai-step", () => fakeStep("Ai"));
vi.mock("../steps/devices-step", () => fakeStep("Devices"));
vi.mock("../steps/tour-step", () => fakeStep("Tour"));

const { OnboardingView } = await import("./onboarding-view");
const { OnboardingGate } = await import("../components/onboarding-gate");

const SOVEREIGN: OnboardingStepId[] = ["account", "profile", "household", "ai", "devices", "tour"];

function sovereign(statuses: OnboardingStepStatus[], isComplete = false): OnboardingState {
  const steps = SOVEREIGN.map((id, i) => ({ id, status: statuses[i] ?? "Pending", isRequired: id === "account" }));
  return {
    flow: "Sovereign",
    steps,
    currentStep: steps.find((s) => s.status === "Current")?.id ?? null,
    isComplete,
    version: 3,
  };
}

function renderAt(path: string) {
  return render(
    <MemoryRouter initialEntries={[path]}>
      <Routes>
        <Route path="/onboarding/:step?" element={<OnboardingView />} />
        <Route
          path="/"
          element={
            <OnboardingGate>
              <p>home page</p>
            </OnboardingGate>
          }
        />
      </Routes>
    </MemoryRouter>,
  );
}

beforeEach(() => {
  hooks.state = { data: undefined, isPending: false, isError: false };
  hooks.completeStep.mockReset();
  hooks.finish.mockReset();
});

describe("OnboardingGate", () => {
  it("sends a user with an unfinished flow to it", async () => {
    hooks.state.data = sovereign(["Completed", "Current"]);

    renderAt("/");

    expect(await screen.findByText("Profile body")).toBeInTheDocument();
    expect(screen.queryByText("home page")).toBeNull();
  });

  it("shows the portal once the flow is complete", () => {
    hooks.state.data = sovereign(["Completed", "Completed", "Completed", "Completed", "Completed", "Completed"], true);

    renderAt("/");

    expect(screen.getByText("home page")).toBeInTheDocument();
  });

  it("fails open when the flow cannot be read", () => {
    hooks.state = { data: undefined, isPending: true, isError: true };

    renderAt("/");

    expect(screen.getByText("home page")).toBeInTheDocument();
  });
});

describe("OnboardingView", () => {
  it("opens the server's current step for a step the user cannot reach yet", async () => {
    hooks.state.data = sovereign(["Completed", "Completed", "Current"]);

    renderAt("/onboarding/devices");

    expect(await screen.findByText("Household body")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Set up the household" })).toBeInTheDocument();
  });

  it("lets the user revisit a finished step", () => {
    hooks.state.data = sovereign(["Completed", "Completed", "Current"]);

    renderAt("/onboarding/profile");

    expect(screen.getByText("Profile body")).toBeInTheDocument();
  });

  it("records a skip and moves on to the step the server reports", async () => {
    hooks.state.data = sovereign(["Completed", "Completed", "Current"]);
    hooks.completeStep.mockImplementation(async () => {
      const next = sovereign(["Completed", "Completed", "Skipped", "Current"]);
      hooks.state.data = next;
      return next;
    });

    renderAt("/onboarding/household");
    await userEvent.click(screen.getByRole("button", { name: "Skip" }));

    expect(hooks.completeStep).toHaveBeenCalledWith({ step: "household", outcome: "Skipped" });
    expect(await screen.findByText("Ai body")).toBeInTheDocument();
  });

  it("goes home after the last step", async () => {
    hooks.state.data = sovereign(["Completed", "Completed", "Completed", "Completed", "Completed", "Current"]);
    hooks.completeStep.mockImplementation(async () => {
      const done = sovereign(["Completed", "Completed", "Completed", "Completed", "Completed", "Completed"], true);
      hooks.state.data = done;
      return done;
    });

    renderAt("/onboarding/tour");
    await userEvent.click(screen.getByRole("button", { name: "Continue" }));

    expect(await screen.findByText("home page")).toBeInTheDocument();
  });

  it("finishes early from the rail", async () => {
    hooks.state.data = sovereign(["Completed", "Current"]);
    hooks.finish.mockImplementation(async () => {
      const done = sovereign(["Completed", "Skipped", "Skipped", "Skipped", "Skipped", "Skipped"], true);
      hooks.state.data = done;
      return done;
    });

    renderAt("/onboarding/profile");
    await userEvent.click(screen.getByRole("button", { name: "Finish later" }));

    expect(hooks.finish).toHaveBeenCalled();
    expect(await screen.findByText("home page")).toBeInTheDocument();
  });
});
