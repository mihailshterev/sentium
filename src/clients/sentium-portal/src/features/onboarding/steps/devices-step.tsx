import { useEffect, useState } from "react";
import { Download, ShieldCheck } from "lucide-react";
import { MyDevicesCard } from "@/features/devices";
import { buttonClass } from "@/shared/ui/button";
import { SwitchRow } from "@/shared/ui/form-controls";
import { StatusMessage } from "@/shared/ui/status-message";
import { StepFooter } from "../components/step-footer";
import styles from "../components/onboarding.module.css";
import { useSettingsGroup } from "../hooks/useSettingsGroup";
import { fetchRootCaFingerprint, ROOT_CA_PATH } from "../lib/certificate";
import type { StepProps } from "./step-props";

interface CompanionValue {
  isCompanionEnabled: boolean;
  isVoiceEnabled: boolean;
}

type CertificateState = { kind: "loading" } | { kind: "none" } | { kind: "ready"; fingerprint: string };

function useRootCertificate(): CertificateState {
  const [state, setState] = useState<CertificateState>({ kind: "loading" });

  useEffect(() => {
    const controller = new AbortController();
    fetchRootCaFingerprint(controller.signal)
      .then((fingerprint) => setState(fingerprint ? { kind: "ready", fingerprint } : { kind: "none" }))
      .catch(() => {
        if (!controller.signal.aborted) {
          setState({ kind: "none" });
        }
      });
    return () => controller.abort();
  }, []);

  return state;
}

function CertificateSection() {
  const certificate = useRootCertificate();
  const plainHttpUrl = `http://${window.location.hostname}${ROOT_CA_PATH}`;

  if (certificate.kind === "loading") {
    return <p className={styles.muted}>Looking for this installation's certificate…</p>;
  }

  if (certificate.kind === "none") {
    return (
      <p className={styles.muted}>
        This installation does not run its own certificate authority (a development setup), so there is nothing to
        trust.
      </p>
    );
  }

  return (
    <>
      <p className={styles.muted}>
        Sentium encrypts traffic with a certificate from its own authority. Each phone or laptop trusts it once; until
        then browsers warn about the connection. On another device open <strong>{plainHttpUrl}</strong> to download it,
        then check that its SHA-256 fingerprint matches:
      </p>
      <code className={styles.fingerprint}>{certificate.fingerprint}</code>
      <ul className={styles.osList}>
        <li>Windows: open the file, Install Certificate, Local Machine, Trusted Root Certification Authorities.</li>
        <li>macOS: open it in Keychain Access, then set Trust to Always Trust.</li>
        <li>iOS: install the profile, then enable it under Settings, General, About, Certificate Trust Settings.</li>
        <li>Android: Settings, Security, Encryption &amp; credentials, Install a certificate, CA certificate.</li>
        <li>Linux: copy it to /usr/local/share/ca-certificates and run update-ca-certificates.</li>
      </ul>
      <div className={styles.tryRow}>
        <a href={ROOT_CA_PATH} download className={buttonClass({ variant: "secondary" })}>
          <Download size={16} aria-hidden="true" />
          Download for this device
        </a>
      </div>
    </>
  );
}

export function DevicesStep({ onComplete, onSkip, onBack, isSaving }: StepProps) {
  const companion = useSettingsGroup<CompanionValue>("companion");
  const [edits, setEdits] = useState<Partial<CompanionValue>>({});
  const [error, setError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const prefs: CompanionValue | null = companion.isLoading
    ? null
    : {
        isCompanionEnabled: edits.isCompanionEnabled ?? companion.value?.isCompanionEnabled ?? true,
        isVoiceEnabled: edits.isVoiceEnabled ?? companion.value?.isVoiceEnabled ?? true,
      };

  const handleContinue = async () => {
    setError(null);
    setSaving(true);
    try {
      if (prefs) {
        await companion.save(prefs);
      }
      await onComplete();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Saving the Companion settings failed.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <>
      <section className={styles.section} aria-labelledby="onb-cert-title">
        <h2 id="onb-cert-title" className={styles.sectionTitle}>
          <ShieldCheck size={15} aria-hidden="true" /> Trust this installation
        </h2>
        <CertificateSection />
      </section>

      <section className={styles.section} aria-labelledby="onb-satelles-title">
        <h2 id="onb-satelles-title" className={styles.sectionTitle}>
          Desktop companion
        </h2>
        <p className={styles.muted}>
          Sentium Satelles runs on household PCs: it reports their health, shows notifications and syncs an Obsidian
          vault. Install it, then pair it with a code from here.
        </p>
        <MyDevicesCard />
      </section>

      <section className={styles.section} aria-labelledby="onb-companion-title">
        <h2 id="onb-companion-title" className={styles.sectionTitle}>
          Companion
        </h2>
        <SwitchRow
          label="Show the Companion"
          description="The animated character that shows what the assistant is doing and opens a quick chat."
          checked={prefs?.isCompanionEnabled ?? true}
          disabled={!prefs}
          onChange={(e) => setEdits((current) => ({ ...current, isCompanionEnabled: e.target.checked }))}
        />
        <SwitchRow
          label="Voice"
          description="Hold the microphone button to talk and hear replies spoken. Needs the speech services."
          checked={prefs?.isVoiceEnabled ?? true}
          disabled={!prefs}
          onChange={(e) => setEdits((current) => ({ ...current, isVoiceEnabled: e.target.checked }))}
        />
      </section>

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
