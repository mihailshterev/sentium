import { useState } from "react";
import { Navigate } from "react-router";
import { Download, Library, RefreshCw, Store } from "lucide-react";
import { Button } from "@/shared/ui/button";
import { useRole } from "@/shared/auth/hooks/useRole";
import { ConfirmDialog } from "@/shared/ui/confirm-dialog";
import { EmptyState } from "@/shared/ui/empty-state";
import { Page } from "@/shared/ui/page";
import { Skeleton } from "@/shared/ui/skeleton";
import { StatusMessage } from "@/shared/ui/status-message";
import { Tabs } from "@/shared/ui/tabs";
import { useBooks, useDeleteBook, useLibraryAvailable, useQueueDownload, useRefreshCatalog } from "@/features/orbis/hooks/useOrbis";
import type { Book } from "@/features/orbis/types/orbis";
import { formatSize } from "@/features/orbis/utils/format";
import { formatRelativeTime } from "@/shared/utils/formatters";
import styles from "../orbis.module.css";
import { BookShelf } from "../components/book-shelf";
import { LibraryUnavailable } from "../components/library-unavailable";
import { CatalogTab } from "../components/catalog-tab";
import { DownloadsTab } from "../components/downloads-tab";

type Tab = "installed" | "catalog" | "downloads";

const TABS = [
  { id: "installed", label: "Installed", icon: <Library />, testId: "orbis-tab-installed" },
  { id: "catalog", label: "Catalog", icon: <Store />, testId: "orbis-tab-catalog" },
  { id: "downloads", label: "Downloads", icon: <Download />, testId: "orbis-tab-downloads" },
];

/** Sovereigns choose what the household's offline library holds: installed books, the Kiwix catalog and downloads. */
export function BooksView() {
  const { isSovereign } = useRole();
  const { data: status, isLoading, available } = useLibraryAvailable();
  const [tab, setTab] = useState<Tab>("installed");

  if (!isSovereign) return <Navigate to="/orbis" replace />;

  return (
    <Page title="Library books" subtitle="Add, update and check the books in the offline library" width="wide">
      {isLoading && <Skeleton height={96} />}
      {status && !available && <LibraryUnavailable status={status} />}
      {available && (
        <>
          <Tabs tabs={TABS} active={tab} onChange={(id) => setTab(id as Tab)} label="Library books views" />
          {tab === "installed" && <InstalledTab />}
          {tab === "catalog" && <CatalogTab />}
          {tab === "downloads" && <DownloadsTab />}
        </>
      )}
    </Page>
  );
}

function InstalledTab() {
  const { data: books, isLoading } = useBooks(true);
  const remove = useDeleteBook();
  const refresh = useRefreshCatalog();
  const update = useQueueDownload();
  const [pending, setPending] = useState<Book | null>(null);

  if (isLoading) return <Skeleton height={160} />;
  if (!books || books.length === 0) {
    return <EmptyState icon={<Library />} title="No books yet" hint="Download books from the Catalog tab, or copy ZIM files into the library's books folder." />;
  }

  const olderBuild = pending?.status === "Active" && books.some((b) => b.slug === pending.slug && b.status === "Superseded");

  const updates = books.filter((b) => b.update && !b.update.downloadId).length;

  return (
    <>
      <div className={styles.toolbar}>
        <p className={styles.muted} data-testid="orbis-update-summary">
          {refresh.data?.lastError
            ? `Could not reach the Kiwix catalog (${refresh.data.lastError}); updates are compared with the catalog as of ${refresh.data.refreshedAt ? formatRelativeTime(refresh.data.refreshedAt) : "never"}.`
            : updates > 0
              ? `${updates} update${updates === 1 ? "" : "s"} available.`
              : refresh.isSuccess
                ? "Every book is up to date."
                : "Updates are never downloaded on their own: check the Kiwix catalog for newer builds when you are online."}
        </p>
        <Button icon={<RefreshCw />} onClick={() => refresh.mutate()} loading={refresh.isPending} data-testid="orbis-check-updates">
          Check for updates
        </Button>
      </div>
      {remove.isError && <StatusMessage variant="error" message={`The book could not be deleted: ${remove.error.message}`} />}
      {update.isError && <StatusMessage variant="error" message={`The update could not be started: ${update.error.message}`} />}
      <BookShelf books={books} onDelete={setPending} onUpdate={(book) => book.update && update.mutate(book.update.catalogEntryId)} />
      <ConfirmDialog
        open={pending !== null}
        title={`Delete ${pending?.title ?? "this book"}?`}
        description={
          pending
            ? `Deletes ${pending.fileName} from the library disk (frees ${formatSize(pending.sizeBytes)}) together with its search index. ` +
              (olderBuild ? "The older build of this book on disk is served instead. " : "") +
              "Without internet it cannot be downloaded again."
            : ""
        }
        confirmLabel="Delete book"
        onConfirm={() => {
          if (pending) remove.mutate(pending.id);
          setPending(null);
        }}
        onCancel={() => setPending(null)}
      />
    </>
  );
}
