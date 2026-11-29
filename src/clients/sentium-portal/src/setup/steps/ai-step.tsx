import styles from "@/features/onboarding/components/onboarding.module.css";
import { StepFooter } from "@/features/onboarding/components/step-footer";
import { FormField } from "@/shared/ui/form-field";
import { Input, Select, SwitchRow } from "@/shared/ui/form-controls";
import { toOptional, type ConfigStepProps } from "./step-props";

export function AiStep({ context, answers, errors, update, onNext, onBack }: ConfigStepProps) {
  const hasGpu = context.hostFacts?.nvidiaGpu ?? false;

  return (
    <>
      <div className={styles.fields}>
        <FormField id="setup-model" label="Default chat model" hint="Declared in infra/llm/models.ini" error={errors.chatModel}>
          <Select
            id="setup-model"
            value={answers.chatModel}
            invalid={!!errors.chatModel}
            onChange={(e) => update({ chatModel: e.target.value })}
          >
            {context.models.map((model) => (
              <option key={model} value={model}>
                {model}
              </option>
            ))}
          </Select>
        </FormField>
      </div>

      <div className={styles.section}>
        <SwitchRow
          label="Use the NVIDIA GPU"
          description={
            hasGpu
              ? "Much faster replies. Needs the NVIDIA Container Toolkit (or Docker Desktop's WSL2 GPU support)."
              : "No NVIDIA GPU was found on this machine; the models run on the CPU."
          }
          checked={answers.useGpu}
          disabled={!hasGpu && !answers.useGpu}
          onChange={(e) => update({ useGpu: e.target.checked })}
        />
      </div>

      <div className={styles.fields}>
        <FormField
          id="setup-hf"
          label="Hugging Face token"
          hint="Optional: only for models from gated repositories. Stored in .env."
          error={errors.huggingFaceToken}
        >
          <Input
            id="setup-hf"
            type="password"
            autoComplete="off"
            value={answers.huggingFaceToken ?? ""}
            invalid={!!errors.huggingFaceToken}
            onChange={(e) => update({ huggingFaceToken: toOptional(e.target.value) })}
          />
        </FormField>
      </div>

      <StepFooter onBack={onBack} onContinue={onNext} isBusy={false} />
    </>
  );
}
