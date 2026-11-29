import { useEffect, useReducer, useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { KeyRound, Loader2 } from "lucide-react";
import styles from "@/features/onboarding/components/onboarding.module.css";
import { CosmosBackground } from "@/shared/ui/cosmos-background";
import { StatusMessage } from "@/shared/ui/status-message";
import { fetchContext, fetchProgress, SetupApiError, startSession } from "./api/setup-api";
import type { SetupContext } from "./api/types";
import { SetupShell } from "./components/setup-shell";
import { initialState, loadDraft, saveDraft, stepIndex, wizardReducer, type WizardState, type WizardStep } from "./state/wizard";
import { AiStep } from "./steps/ai-step";
import { BackupsStep } from "./steps/backups-step";
import { DoneStep } from "./steps/done-step";
import { FeaturesStep } from "./steps/features-step";
import { InstallStep } from "./steps/install-step";
import { NetworkStep } from "./steps/network-step";
import { ReviewStep } from "./steps/review-step";
import type { ConfigStepProps } from "./steps/step-props";
import { WelcomeStep } from "./steps/welcome-step";
import setup from "./setup.module.css";

const PROGRESS_POLL_MS = 2_000;
const TOKEN_PARAM = "token";

type SessionState = "starting" | "ready" | "denied";

/**
 * Trades the one-time token in the URL fragment (never sent to a server, never logged) for the session cookie, then
 * drops it from the address bar. Without a token an existing cookie may still be valid; the first request tells.
 */
const tokenInUrl = () => new URLSearchParams(window.location.hash.slice(1)).get(TOKEN_PARAM);

function useSession(): SessionState {
  const [state, setState] = useState<SessionState>(() => (tokenInUrl() ? "starting" : "ready"));

  useEffect(() => {
    const token = tokenInUrl();
    if (!token) {
      return;
    }

    startSession(token)
      .then(() => {
        window.history.replaceState(null, "", window.location.pathname);
        setState("ready");
      })
      .catch(() => setState("denied"));
  }, []);

  return state;
}

function Centered({ children }: { children: React.ReactNode }) {
  return (
    <div className={styles.root}>
      <CosmosBackground />
      {children}
    </div>
  );
}

export function SetupApp() {
  const session = useSession();
  const context = useQuery({ queryKey: ["setup-context"], queryFn: fetchContext, enabled: session === "ready", retry: false });

  const denied = session === "denied" || (context.error instanceof SetupApiError && context.error.status === 401);
  if (denied) {
    return (
      <Centered>
        <main className={`frame ${setup.notice}`}>
          <StatusMessage
            variant="error"
            icon={<KeyRound />}
            message="This link is no longer valid. Open the address the installer printed in its terminal, or run it again."
          />
        </main>
      </Centered>
    );
  }

  if (context.error) {
    return (
      <Centered>
        <StatusMessage variant="error" message={`The setup service failed: ${context.error.message}`} />
      </Centered>
    );
  }

  if (!context.data) {
    return (
      <Centered>
        <Loader2 className="animate-spin" size={40} color="var(--accent)" aria-label="Loading" />
      </Centered>
    );
  }

  return <Wizard context={context.data} />;
}

function restore(context: SetupContext): WizardState {
  if (context.installRunning) {
    return initialState(context.config, "install");
  }

  // The draft never holds the Hugging Face token; take it from the existing configuration instead.
  const draft = loadDraft();
  return draft
    ? initialState({ ...draft.answers, huggingFaceToken: context.config.huggingFaceToken }, draft.step)
    : initialState(context.config);
}

function Wizard({ context }: { context: SetupContext }) {
  const [state, dispatch] = useReducer(wizardReducer, context, restore);
  const { step, answers, errors } = state;
  const installing = step === "install" || step === "done";

  const progress = useQuery({
    queryKey: ["setup-progress"],
    queryFn: fetchProgress,
    enabled: installing,
    refetchInterval: installing ? PROGRESS_POLL_MS : false,
  });

  useEffect(() => saveDraft(state), [state]);

  // Which way the step slides: remembered across renders, updated while rendering when the step changes.
  const [shown, setShown] = useState<{ step: WizardStep; direction: "forward" | "back" }>({ step, direction: "forward" });
  if (shown.step !== step) {
    setShown({ step, direction: stepIndex(step) < stepIndex(shown.step) ? "back" : "forward" });
  }

  const props: ConfigStepProps = {
    context,
    answers,
    errors,
    update: (patch) => dispatch({ type: "update", patch }),
    onNext: () => dispatch({ type: "next" }),
    onBack: step === "welcome" ? null : () => dispatch({ type: "back" }),
  };

  const content: Record<WizardStep, React.ReactNode> = {
    welcome: <WelcomeStep {...props} />,
    network: <NetworkStep {...props} />,
    ai: <AiStep {...props} />,
    features: <FeaturesStep {...props} />,
    backups: <BackupsStep {...props} />,
    review: (
      <ReviewStep
        {...props}
        applyError={state.applyError}
        onApplied={() => dispatch({ type: "applied" })}
        onApplyFailed={(message, fieldErrors) => dispatch({ type: "applyFailed", message, errors: fieldErrors })}
      />
    ),
    install: (
      <InstallStep
        answers={answers}
        progress={progress.data}
        onBack={() => dispatch({ type: "goTo", step: "review" })}
        onContinue={() => dispatch({ type: "installed" })}
      />
    ),
    done: <DoneStep answers={answers} progress={progress.data} />,
  };

  return (
    <SetupShell
      step={step}
      direction={shown.direction}
      reconfigure={context.reconfigure}
      onJump={installing ? null : (target) => dispatch({ type: "goTo", step: target })}
    >
      {content[step]}
    </SetupShell>
  );
}
