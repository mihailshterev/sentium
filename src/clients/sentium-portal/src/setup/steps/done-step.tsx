import { useMutation } from "@tanstack/react-query";
import { Download, ExternalLink } from "lucide-react";
import styles from "@/features/onboarding/components/onboarding.module.css";
import { buttonClass } from "@/shared/ui/button";
import { Button } from "@/shared/ui/button";
import { StatusMessage } from "@/shared/ui/status-message";
import { finishSetup, ROOT_CA_URL } from "../api/setup-api";
import type { SetupConfig, SetupProgress } from "../api/types";

interface DoneStepProps {
  answers: SetupConfig;
  progress: SetupProgress | undefined;
}

export function DoneStep({ answers, progress }: DoneStepProps) {
  const finish = useMutation({ mutationFn: finishSetup });
  const url = progress?.readiness?.url ?? `https://${answers.hostnames.split(",")[0].trim()}`;
  const hostname = new URL(url).hostname;

  if (finish.isSuccess || progress?.finished) {
    return (
      <StatusMessage
        variant="success"
        message="The installer has stopped this wizard. You can close the tab; run the installer again to change settings."
      />
    );
  }

  return (
    <>
      <div className={styles.section}>
        <h2 className={styles.sectionTitle}>1. Trust the certificate</h2>
        <p className={styles.muted}>
          Download this installation's root certificate and trust it on this machine and on every phone or laptop that
          will use Sentium. Compare the fingerprint on each device:
        </p>
        {progress?.rootCaFingerprint && <code className={styles.fingerprint}>{progress.rootCaFingerprint}</code>}
        <div className={styles.tryRow}>
          <a href={ROOT_CA_URL} download className={buttonClass({ variant: "secondary" })}>
            <Download size={16} aria-hidden="true" />
            Download the certificate
          </a>
        </div>
        <p className={styles.muted}>
          Other devices can fetch it later from <strong>http://{hostname}/sentium-root-ca.crt</strong>; the welcome flow
          in the portal explains each platform.
        </p>
      </div>

      <div className={styles.section}>
        <h2 className={styles.sectionTitle}>2. Make the name resolve</h2>
        <p className={styles.muted}>
          Add <strong>{hostname}</strong> to your router's DNS, pointing at this machine's LAN address, or to each
          device's hosts file. On this machine alone, a hosts entry for 127.0.0.1 is enough.
        </p>
      </div>

      <div className={styles.section}>
        <h2 className={styles.sectionTitle}>3. Claim it</h2>
        <p className={styles.muted}>The first account created in the portal becomes the Sovereign of this installation.</p>
        <div className={styles.tryRow}>
          <a href={`${url}/welcome`} target="_blank" rel="noopener" className={buttonClass({ variant: "primary" })}>
            <ExternalLink size={16} aria-hidden="true" />
            Open Sentium
          </a>
        </div>
      </div>

      {finish.error && <StatusMessage variant="error" message={finish.error.message} />}

      <footer className={styles.footer}>
        <span className={styles.muted}>Finishing stops this wizard; Sentium keeps running.</span>
        <Button variant="secondary" loading={finish.isPending} onClick={() => finish.mutate()}>
          Finish
        </Button>
      </footer>
    </>
  );
}
