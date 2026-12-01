import styles from "@/features/onboarding/components/onboarding.module.css";
import { StepFooter } from "@/features/onboarding/components/step-footer";
import { FormField } from "@/shared/ui/form-field";
import { Input, SwitchRow } from "@/shared/ui/form-controls";
import { StatusMessage } from "@/shared/ui/status-message";
import type { ConfigStepProps } from "./step-props";

export function FeaturesStep({ context, answers, errors, update, onNext, onBack }: ConfigStepProps) {
  const isWindows = context.hostFacts?.os === "windows";

  return (
    <>
      <div className={styles.section}>
        <SwitchRow
          label="Voice"
          description="Push-to-talk and spoken replies for the Companion: two CPU containers, one of them a ~5 GB image."
          checked={answers.speechEnabled}
          onChange={(e) => update({ speechEnabled: e.target.checked })}
        />
        <SwitchRow
          label="Offline library"
          description="Wikipedia, Stack Exchange, Gutenberg and maps that keep working without internet. Books are large: a full English Wikipedia is about 110 GB."
          checked={answers.libraryEnabled}
          onChange={(e) => update({ libraryEnabled: e.target.checked })}
        />
        <SwitchRow
          label="Tool servers in the sandbox"
          description="Lets Sovereigns run stdio MCP servers as hardened containers (see docs/mcp-servers.md). Off is the safe default."
          checked={answers.mcpEnabled}
          onChange={(e) => update({ mcpEnabled: e.target.checked })}
        />
      </div>

      <div className={styles.fields}>
        <FormField
          id="setup-jobs"
          label="Sandbox working folder"
          hint="The same path on the host and inside the sandbox, because it starts sibling containers."
          error={errors.sandboxJobsDirectory}
        >
          <Input
            id="setup-jobs"
            value={answers.sandboxJobsDirectory}
            invalid={!!errors.sandboxJobsDirectory}
            onChange={(e) => update({ sandboxJobsDirectory: e.target.value })}
          />
        </FormField>
        {answers.libraryEnabled && (
          <FormField
            id="setup-library"
            label="Library folder"
            hint={`A folder on a large disk for the books (${freeSpace(context.hostFacts?.diskFreeBytes)}). Leave empty to keep them in a Docker volume.`}
            error={errors.libraryDirectory}
          >
            <Input
              id="setup-library"
              value={answers.libraryDirectory ?? ""}
              placeholder="/mnt/data/orbis"
              invalid={!!errors.libraryDirectory}
              onChange={(e) => update({ libraryDirectory: e.target.value || null })}
            />
          </FormField>
        )}
      </div>

      {isWindows && (
        <StatusMessage
          variant="info"
          message="On Windows the folder must be a path inside your WSL2 distribution (the default /tmp/sentium-sandbox is)."
        />
      )}

      <StepFooter onBack={onBack} onContinue={onNext} isBusy={false} />
    </>
  );
}

function freeSpace(bytes: number | undefined): string {
  return bytes ? `${Math.floor(bytes / 1024 ** 3)} GB free on the install disk` : "free space unknown";
}
