import { Download, Pause, Play, X } from "lucide-react";
import { Badge } from "@/shared/ui/badge";
import { Button } from "@/shared/ui/button";
import { EmptyState } from "@/shared/ui/empty-state";
import { Skeleton } from "@/shared/ui/skeleton";
import { formatRelativeTime } from "@/shared/utils/formatters";
import { useChangeDownload, useDownloads } from "@/features/orbis/hooks/useOrbis";
import type { BookDownload, DownloadState } from "@/features/orbis/types/orbis";
import { formatSize } from "@/features/orbis/utils/format";
import styles from "../orbis.module.css";

const STATE_TONE: Record<DownloadState, "neutral" | "accent" | "success" | "warning" | "danger" | "info"> = {
  Queued: "neutral",
  Running: "accent",
  Verifying: "info",
  Paused: "warning",
  Completed: "success",
  Failed: "danger",
  Cancelled: "neutral",
};

/** One download at a time; the rest wait their turn. Progress updates live. */
export function DownloadsTab() {
  const { data: downloads, isLoading } = useDownloads();

  if (isLoading) return <Skeleton height={120} />;

  if (!downloads || downloads.length === 0) {
    return <EmptyState icon={<Download />} title="No downloads" hint="Choose books in the Catalog tab; they download here, one at a time." />;
  }

  return (
    <ul className={styles.results} data-testid="orbis-downloads">
      {downloads.map((download) => (
        <li key={download.id}>
          <DownloadRow download={download} />
        </li>
      ))}
    </ul>
  );
}

function DownloadRow({ download }: { download: BookDownload }) {
  const change = useChangeDownload();
  const percent = download.totalBytes > 0 ? Math.min(100, Math.round((download.downloadedBytes / download.totalBytes) * 100)) : 0;
  const open = download.state === "Queued" || download.state === "Running" || download.state === "Paused" || download.state === "Failed";

  return (
    <div className={styles.result} data-testid="orbis-download">
      <span className={styles.toolbar}>
        <span className={styles.resultTitle}>
          {download.title} <span className={styles.resultBook}>{download.flavour}</span>
        </span>
        <Badge tone={STATE_TONE[download.state]}>{download.isUpdate ? `update · ${download.state.toLowerCase()}` : download.state.toLowerCase()}</Badge>
      </span>

      {download.state !== "Completed" && download.state !== "Cancelled" && (
        <progress className={styles.progress} max={100} value={percent} aria-label={`${download.title} download progress`} />
      )}

      <span className={styles.bookMeta}>
        {[`${formatSize(download.downloadedBytes)} of ${formatSize(download.totalBytes)} (${percent}%)`, download.fileName, formatRelativeTime(download.updatedAt)]
          .filter(Boolean)
          .join(" · ")}
      </span>

      {download.lastError && <p className={styles.bookError}>{download.lastError}</p>}

      {open && (
        <span className={styles.actions}>
          {(download.state === "Queued" || download.state === "Running") && (
            <Button size="sm" icon={<Pause />} onClick={() => change.mutate({ id: download.id, action: "pause" })} loading={change.isPending}>
              Pause
            </Button>
          )}
          {(download.state === "Paused" || download.state === "Failed") && (
            <Button size="sm" icon={<Play />} onClick={() => change.mutate({ id: download.id, action: "resume" })} loading={change.isPending}>
              {download.state === "Failed" ? "Retry" : "Resume"}
            </Button>
          )}
          <Button size="sm" variant="ghost" icon={<X />} onClick={() => change.mutate({ id: download.id, action: "cancel" })} loading={change.isPending}>
            Cancel
          </Button>
        </span>
      )}
    </div>
  );
}
