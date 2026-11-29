import { useState } from "react";
import { Link } from "react-router";
import { ExternalLink } from "lucide-react";
import { useModels } from "@/features/models/hooks/useModels";
import { useServiceHealth } from "@/features/vigil/hooks/useServiceHealth";
import type { ServiceHealthStatus } from "@/features/vigil/types/serviceHealth";
import { buttonClass } from "@/shared/ui/button";
import { FormField } from "@/shared/ui/form-field";
import { ModelSelector } from "@/shared/ui/model-selector";
import { StatusMessage } from "@/shared/ui/status-message";
import { StepFooter } from "../components/step-footer";
import styles from "../components/onboarding.module.css";
import { useSettingsGroup } from "../hooks/useSettingsGroup";
import type { StepProps } from "./step-props";

type Tone = "ready" | "busy" | "down" | "off";

interface Component {
  /** Vigil's target name. */
  target: string;
  label: string;
  description: string;
  /** A model server reports unhealthy while it downloads or loads, which right after an install is expected. */
  loadsModel?: boolean;
}

const COMPONENTS: Component[] = [
  { target: "LLM", label: "Chat model", description: "Answers in chats, agents and workflows.", loadsModel: true },
  { target: "Embeddings", label: "Knowledge search", description: "Turns documents into searchable meaning.", loadsModel: true },
  { target: "Speech-to-text", label: "Listening", description: "Push-to-talk for the Companion. Optional." },
  { target: "Text-to-speech", label: "Speaking", description: "Spoken replies. Optional." },
  { target: "Object storage", label: "File storage", description: "Workspace files and attachments." },
  { target: "Backup", label: "Backups", description: "Nightly archives of everything." },
];

const TRY_PROMPT = "In two sentences, what can you help me with in this household?";

function readiness(component: Component, service: ServiceHealthStatus | undefined): { tone: Tone; text: string } {
  if (!service) {
    return { tone: "off", text: "not set up" };
  }
  switch (service.status) {
    case "Healthy":
      return { tone: "ready", text: "ready" };
    case "Degraded":
      return { tone: "busy", text: "degraded" };
    case "Unhealthy":
      return component.loadsModel ? { tone: "busy", text: "loading" } : { tone: "down", text: "unavailable" };
    default:
      return { tone: "busy", text: "checking" };
  }
}

export function AiStep({ onComplete, onSkip, onBack, isSaving }: StepProps) {
  const { services, isLoading } = useServiceHealth();
  const { models, defaultModel } = useModels();
  const inference = useSettingsGroup<{ defaultModel: string }>("inference");
  const [chosenModel, setModel] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const model = chosenModel ?? inference.value?.defaultModel ?? defaultModel ?? "";

  const chat = services.find((s) => s.serviceName === "LLM");
  const chatReady = chat?.status === "Healthy";

  const handleContinue = async () => {
    setError(null);
    setSaving(true);
    try {
      if (model && model !== inference.value?.defaultModel) {
        await inference.save({ defaultModel: model });
      }
      await onComplete();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Saving the default model failed.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <>
      <div className={styles.grid} aria-busy={isLoading || undefined}>
        {COMPONENTS.map((component) => {
          const state = readiness(
            component,
            services.find((s) => s.serviceName === component.target),
          );
          return (
            <div key={component.target} className={styles.tile}>
              <div className={styles.tileHead}>
                <span>{component.label}</span>
                <span className={styles.state} data-tone={state.tone}>
                  <span className={styles.dot} aria-hidden="true" />
                  {state.text}
                </span>
              </div>
              <p className={styles.tileBody}>{component.description}</p>
            </div>
          );
        })}
      </div>

      {!isLoading && !chatReady && (
        <StatusMessage
          variant="info"
          message="The first start downloads a few gigabytes of models. You can carry on meanwhile; Home tells you when they are ready."
        />
      )}

      <div className={styles.section}>
        <FormField id="onb-default-model" label="Default chat model" hint="Agents use it unless they pick their own.">
          <ModelSelector className={styles.model} models={models} value={model} onChange={setModel} />
        </FormField>
      </div>

      <div className={styles.section}>
        <h2 className={styles.sectionTitle}>Try it</h2>
        <p className={styles.muted}>
          Open the Assistant in a new tab and ask, for example: <q>{TRY_PROMPT}</q>
        </p>
        <div className={styles.tryRow}>
          <Link
            to="/assistant"
            target="_blank"
            rel="noopener"
            className={buttonClass({ variant: "secondary" })}
            aria-disabled={!chatReady || undefined}
          >
            <ExternalLink size={16} aria-hidden="true" />
            Open the Assistant
          </Link>
        </div>
      </div>

      {error && <StatusMessage variant="error" message={error} />}

      <StepFooter
        onBack={onBack}
        onSkip={() => void onSkip()}
        onContinue={() => void handleContinue()}
        isBusy={isSaving || saving}
      />
    </>
  );
}
