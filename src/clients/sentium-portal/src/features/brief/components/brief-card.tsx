import { Link } from "react-router";
import { RefreshCw, Sunrise } from "lucide-react";
import styles from "./brief-card.module.css";
import type { DailyBrief, DailyBriefItem, DailyBriefSection, DailyBriefTone } from "@/features/brief/types/brief";
import { Button } from "@/shared/ui/button";
import { Card, CardHeader } from "@/shared/ui/card";
import { EmptyState } from "@/shared/ui/empty-state";
import { Skeleton } from "@/shared/ui/skeleton";

const LOCALE = "en-GB";

const TONES: Record<DailyBriefTone, string> = {
  Neutral: "neutral",
  Good: "ok",
  Warning: "warning",
  Critical: "critical",
};

interface BriefCardProps {
  brief: DailyBrief | undefined;
  loading: boolean;
  requesting: boolean;
  onRegenerate: () => void;
}

/** Today's Daily Brief on Home: the model's summary, then the sections it was written from. */
export function BriefCard({ brief, loading, requesting, onRegenerate }: BriefCardProps) {
  const generating = brief?.state === "Generating";
  const hasContent = (brief?.sections.length ?? 0) > 0 || Boolean(brief?.narrative);

  return (
    <Card padding="none" as="section" aria-label="Daily brief" className={styles.card}>
      <CardHeader
        title="Daily brief"
        description={brief ? formatDate(brief.date) : undefined}
        actions={
          brief && (
            <Button
              size="sm"
              variant="ghost"
              icon={<RefreshCw />}
              loading={generating || requesting}
              disabled={generating || requesting}
              onClick={onRegenerate}
            >
              {brief.state === "Pending" ? "Generate now" : "Regenerate"}
            </Button>
          )
        }
      />

      {loading || !brief ? (
        <BriefSkeleton />
      ) : !hasContent && generating ? (
        <div className={styles.body}>
          <p className={styles.note} aria-live="polite">
            Writing your brief…
          </p>
          <BriefSkeleton />
        </div>
      ) : !hasContent ? (
        <EmptyState
          compact
          icon={<Sunrise />}
          title={brief.isScheduled ? `Your brief arrives at ${formatTime(brief.scheduledFor)}` : "Your daily brief is turned off"}
          hint={
            brief.isScheduled
              ? "Generate it now to see your day at a glance."
              : "Generate one now, or turn it back on in Settings."
          }
        />
      ) : (
        <div className={styles.body}>
          {generating && (
            <p className={styles.note} aria-live="polite">
              Updating your brief…
            </p>
          )}

          {brief.narrative ? (
            <div className={styles.narrative}>
              {brief.narrative.split(/\n{2,}/).map((paragraph, index) => (
                <p key={index}>{paragraph}</p>
              ))}
            </div>
          ) : (
            <p className={styles.note}>Summary unavailable right now, so here are the details.</p>
          )}

          {brief.sections.length > 0 && (
            <div className={styles.sections}>
              {brief.sections.map((section) => (
                <BriefSectionList key={section.key} section={section} />
              ))}
            </div>
          )}

          {brief.generatedAt && <p className={styles.meta}>generated {formatTime(brief.generatedAt)}</p>}
        </div>
      )}
    </Card>
  );
}

function BriefSectionList({ section }: { section: DailyBriefSection }) {
  return (
    <section className={styles.section} aria-label={section.title}>
      <h3 className={styles.sectionTitle}>{section.title}</h3>
      <ul className={styles.items}>
        {section.items.map((item, index) => (
          <li key={index}>
            <BriefItemRow item={item} />
          </li>
        ))}
      </ul>
    </section>
  );
}

function BriefItemRow({ item }: { item: DailyBriefItem }) {
  const content = (
    <>
      <span className={styles.toneDot} data-tone={TONES[item.tone]} aria-hidden="true" />
      <span className={styles.itemText}>{item.text}</span>
      {item.detail && <span className={styles.itemDetail}>{item.detail}</span>}
    </>
  );

  return isPortalPath(item.link) ? (
    <Link to={item.link} className={styles.item}>
      {content}
    </Link>
  ) : (
    <span className={styles.item}>{content}</span>
  );
}

function BriefSkeleton() {
  return (
    <div className={styles.skeleton} aria-busy="true">
      <Skeleton height={16} />
      <Skeleton height={16} width="80%" />
      <Skeleton height={16} width="60%" />
    </div>
  );
}

/** Only in-app paths are followed; the server drops anything else, and this keeps it that way. */
function isPortalPath(link: string | null): link is string {
  return link !== null && link.startsWith("/") && !link.startsWith("//");
}

function formatTime(iso: string): string {
  return new Date(iso).toLocaleTimeString(LOCALE, { hour: "2-digit", minute: "2-digit" });
}

function formatDate(date: string): string {
  return new Date(`${date}T00:00:00`).toLocaleDateString(LOCALE, { weekday: "long", day: "numeric", month: "long" });
}
