import { useState } from "react";
import { BookOpen, Download, RefreshCw } from "lucide-react";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";
import { Badge } from "@/shared/ui/badge";
import { Button } from "@/shared/ui/button";
import { EmptyState } from "@/shared/ui/empty-state";
import { SearchInput, Select } from "@/shared/ui/form-controls";
import { Skeleton } from "@/shared/ui/skeleton";
import { StatusMessage } from "@/shared/ui/status-message";
import { formatRelativeTime } from "@/shared/utils/formatters";
import { catalogIllustrationUrl } from "@/features/orbis/api/orbis.service";
import { useCatalog, useCatalogFacets, useCatalogStatus, useQueueDownload, useRefreshCatalog } from "@/features/orbis/hooks/useOrbis";
import type { CatalogEntry } from "@/features/orbis/types/orbis";
import { formatSize } from "@/features/orbis/utils/format";
import styles from "../orbis.module.css";

const PAGE_SIZE = 30;
const numberFormat = new Intl.NumberFormat();

/** The Kiwix catalog, cached so it can be browsed offline; downloading needs the internet. */
export function CatalogTab() {
  const [text, setText] = useState("");
  const [language, setLanguage] = useState("");
  const [category, setCategory] = useState("");
  const [page, setPage] = useState(1);
  const q = useDebouncedValue(text.trim(), 300);

  const { data: status } = useCatalogStatus();
  const { data: facets } = useCatalogFacets();
  const refresh = useRefreshCatalog();
  const { data: catalog, isLoading } = useCatalog({
    q: q || undefined,
    language: language || undefined,
    category: category || undefined,
    page,
    pageSize: PAGE_SIZE,
  });

  const neverFetched = status && !status.refreshedAt;

  return (
    <section className={styles.section} aria-label="Kiwix catalog">
      <div className={styles.toolbar}>
        <p className={styles.muted} data-testid="orbis-catalog-status">
          {status?.refreshedAt ? `Catalog as of ${formatRelativeTime(status.refreshedAt)} · ${numberFormat.format(status.entryCount)} books` : "The catalog has not been fetched yet."}
        </p>
        <Button icon={<RefreshCw />} onClick={() => refresh.mutate()} loading={refresh.isPending} data-testid="orbis-catalog-refresh">
          Refresh catalog
        </Button>
      </div>

      {status?.lastError && (
        <StatusMessage
          variant="warning"
          message={`The catalog could not be refreshed (${status.lastError}). ${status.refreshedAt ? "Showing the cached catalog; downloads need the internet." : "Connect to the internet to browse it."}`}
        />
      )}

      {neverFetched ? (
        <EmptyState icon={<BookOpen />} title="No catalog yet" hint="Refresh the catalog while online to choose books to download." />
      ) : (
        <>
          <div className={styles.filters}>
            <SearchInput
              value={text}
              onChange={(e) => {
                setText(e.target.value);
                setPage(1);
              }}
              placeholder="Find a book, e.g. wikipedia, stackoverflow, gutenberg"
              aria-label="Search the catalog"
              wrapperClassName={styles.filterSearch}
            />
            <Select
              value={language}
              onChange={(e) => {
                setLanguage(e.target.value);
                setPage(1);
              }}
              aria-label="Language"
            >
              <option value="">All languages</option>
              {facets?.languages.map((f) => (
                <option key={f.value} value={f.value}>
                  {f.value} ({f.count})
                </option>
              ))}
            </Select>
            <Select
              value={category}
              onChange={(e) => {
                setCategory(e.target.value);
                setPage(1);
              }}
              aria-label="Category"
            >
              <option value="">All categories</option>
              {facets?.categories.map((f) => (
                <option key={f.value} value={f.value}>
                  {f.value} ({f.count})
                </option>
              ))}
            </Select>
          </div>

          {isLoading && <Skeleton height={160} />}
          {catalog && catalog.items.length === 0 && <p className={styles.muted}>No book in the catalog matches.</p>}
          {catalog && catalog.items.length > 0 && (
            <>
              <ul className={styles.shelf} data-testid="orbis-catalog">
                {catalog.items.map((entry) => (
                  <li key={entry.id}>
                    <CatalogCard entry={entry} />
                  </li>
                ))}
              </ul>
              <div className={styles.pager}>
                <Button disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>
                  Previous
                </Button>
                <span className={styles.muted}>
                  Page {catalog.page} of {Math.max(1, catalog.totalPages)}
                </span>
                <Button disabled={page >= catalog.totalPages} onClick={() => setPage((p) => p + 1)}>
                  Next
                </Button>
              </div>
            </>
          )}
        </>
      )}
    </section>
  );
}

function CatalogCard({ entry }: { entry: CatalogEntry }) {
  const queue = useQueueDownload();
  const canDownload = entry.install === "NotInstalled" || entry.install === "UpdateAvailable";

  return (
    <div className={styles.book} data-testid="orbis-catalog-entry">
      {entry.hasIllustration ? (
        <img className={styles.bookIcon} src={catalogIllustrationUrl(entry.id)} alt="" loading="lazy" />
      ) : (
        <span className={styles.bookIconPlaceholder} aria-hidden="true">
          <BookOpen size={20} />
        </span>
      )}
      <span className={styles.bookBody}>
        <span className={styles.bookTitle}>{entry.title}</span>
        {entry.summary && <p className={styles.bookDescription}>{entry.summary}</p>}
        <span className={styles.bookMeta}>
          {[entry.flavour || entry.name, entry.language, entry.date?.slice(0, 7), `${numberFormat.format(entry.articleCount)} articles`, formatSize(entry.sizeBytes)]
            .filter(Boolean)
            .join(" · ")}
        </span>
        <span className={styles.bookBadges}>
          {entry.install === "Installed" && <Badge tone="success">in library</Badge>}
          {entry.install === "UpdateAvailable" && <Badge tone="info">update for {entry.installedDate?.slice(0, 7)}</Badge>}
          {entry.install === "Downloading" && <Badge tone="accent">downloading</Badge>}
        </span>
        {canDownload && (
          <span>
            <Button
              size="sm"
              icon={<Download />}
              onClick={() => queue.mutate(entry.id)}
              loading={queue.isPending}
              data-testid="orbis-catalog-download"
            >
              {entry.install === "UpdateAvailable" ? "Update" : "Download"}
            </Button>
          </span>
        )}
        {queue.isError && <p className={styles.bookError}>{queue.error.message}</p>}
      </span>
    </div>
  );
}
