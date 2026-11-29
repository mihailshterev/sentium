import { Link } from "react-router";
import { NAV_GROUPS } from "@/app/components/navbar/nav-config";
import { useRole } from "@/shared/auth/hooks/useRole";
import { StepFooter } from "../components/step-footer";
import styles from "../components/onboarding.module.css";
import type { StepProps } from "./step-props";

/** One link per sidebar group: enough of a map to find the rest. */
const HIGHLIGHTS_PER_GROUP = 2;

export function TourStep({ onComplete, onBack, isSaving }: StepProps) {
  const { isSovereign } = useRole();

  const highlights = NAV_GROUPS.flatMap((group) =>
    group.links
      .filter((link) => isSovereign || !link.sovereignOnly)
      .slice(0, HIGHLIGHTS_PER_GROUP)
      .map((link) => ({ ...link, group: group.label })),
  );

  return (
    <>
      <div className={styles.grid}>
        {highlights.map(({ to, label, description, icon: Icon, group }) => (
          <Link key={to} to={to} className={styles.tile} target="_blank" rel="noopener">
            <span className={styles.tileHead}>
              <span>
                <Icon size={15} aria-hidden="true" /> {label}
              </span>
              <span className={styles.state} data-tone="off">
                {group.toLowerCase()}
              </span>
            </span>
            <span className={styles.tileBody}>{description}</span>
          </Link>
        ))}
      </div>

      <p className={styles.muted}>
        Press <kbd>Ctrl</kbd> + <kbd>K</kbd> anywhere to jump to a page or start a chat.
      </p>

      <StepFooter onBack={onBack} onContinue={() => void onComplete()} continueLabel="Go to Home" isBusy={isSaving} />
    </>
  );
}
