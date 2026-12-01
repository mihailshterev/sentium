import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router";
import { BookOpen, Globe2, Library, RefreshCw, Settings2 } from "lucide-react";
import { useRole } from "@/shared/auth/hooks/useRole";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";
import { Button, buttonClass } from "@/shared/ui/button";
import { EmptyState } from "@/shared/ui/empty-state";
import { SearchInput } from "@/shared/ui/form-controls";
import { Page } from "@/shared/ui/page";
import { Skeleton } from "@/shared/ui/skeleton";
import { StatCard, StatGrid } from "@/shared/ui/stat-card";
import { StatusMessage } from "@/shared/ui/status-message";
import { useBooks, useLibraryAvailable, useLibrarySearch, useRescanLibrary } from "@/features/orbis/hooks/useOrbis";
import { formatSize } from "@/features/orbis/utils/format";
import { BookShelf } from "../components/book-shelf";
import { LibraryUnavailable } from "../components/library-unavailable";
import { SearchResults } from "../components/search-results";
import styles from "../orbis.module.css";

const QUERY_PARAM = "q";
const numberFormat = new Intl.NumberFormat();

/** The household's offline library: Kiwix archives searchable and readable without internet. */
export function LibraryView() {
  const { data: status, isLoading, available } = useLibraryAvailable();
  const { isSovereign } = useRole();

  return (
    <Page
      title="Library"
      subtitle="World knowledge that works without internet: Wikipedia and other Kiwix archives"
      width="wide"
      actions={isSovereign && available ? <SovereignActions /> : null}
    >
      {isLoading && <Skeleton height={96} />}
      {status && !available && <LibraryUnavailable status={status} />}
      {status && available && <ConfiguredLibrary serverReachable={status.serverReachable} isSovereign={isSovereign} />}
    </Page>
  );
}

function SovereignActions() {
  const rescan = useRescanLibrary();
  return (
    <>
      <Button icon={<RefreshCw />} onClick={() => rescan.mutate()} loading={rescan.isPending} data-testid="orbis-rescan">
        Rescan books
      </Button>
      <Link to="/orbis/books" className={buttonClass({ variant: "primary" })} data-testid="orbis-manage">
        <Settings2 size={16} aria-hidden="true" /> Manage books
      </Link>
    </>
  );
}

function ConfiguredLibrary({ serverReachable, isSovereign }: { serverReachable: boolean; isSovereign: boolean }) {
  const { data: books, isLoading } = useBooks(isSovereign);
  const active = books?.filter((b) => b.status === "Active") ?? [];
  const inactive = books?.filter((b) => b.status !== "Active") ?? [];

  if (isLoading) {
    return <Skeleton height={160} />;
  }

  return (
    <>
      {!serverReachable && (
        <StatusMessage
          variant="warning"
          message="The library server (kiwix-serve) is not answering, so search and the reader are unavailable. Assistants can still read articles."
        />
      )}

      {active.length === 0 ? (
        <EmptyState
          icon={<BookOpen />}
          title="No books yet"
          hint={
            isSovereign
              ? "Choose books in Manage books → Catalog, or copy ZIM files from library.kiwix.org into the library's books folder; they appear here after the next scan."
              : "A Sovereign adds books to the household library."
          }
        />
      ) : (
        <>
          <LibraryStats books={active.length} articles={active.reduce((n, b) => n + b.articleCount, 0)} bytes={active.reduce((n, b) => n + b.sizeBytes, 0)} />
          <LibrarySearch />
          <section className={styles.section} aria-label="Books">
            <h2 className={styles.sectionTitle}>Books</h2>
            <BookShelf books={active} />
          </section>
        </>
      )}

      {inactive.length > 0 && (
        <section className={styles.section} aria-label="Books not served">
          <h2 className={styles.sectionTitle}>Not served</h2>
          <BookShelf books={inactive} />
        </section>
      )}
    </>
  );
}

function LibraryStats({ books, articles, bytes }: { books: number; articles: number; bytes: number }) {
  return (
    <StatGrid>
      <StatCard icon={<Library />} iconColor="accent" label="books" value={books} />
      <StatCard icon={<BookOpen />} iconColor="blue" label="articles" value={numberFormat.format(articles)} />
      <StatCard icon={<Globe2 />} iconColor="green" label="on disk" value={formatSize(bytes)} hint="readable offline" />
    </StatGrid>
  );
}

function LibrarySearch() {
  const [params, setParams] = useSearchParams();
  const [text, setText] = useState(params.get(QUERY_PARAM) ?? "");
  const query = useDebouncedValue(text.trim(), 300);
  const { data: hits, isFetching, isError } = useLibrarySearch(query);

  useEffect(() => {
    setParams(
      (current) => {
        if (query) current.set(QUERY_PARAM, query);
        else current.delete(QUERY_PARAM);
        return current;
      },
      { replace: true },
    );
  }, [query, setParams]);

  return (
    <section className={styles.section} aria-label="Search the library">
      <h2 className={styles.sectionTitle}>Search</h2>
      <SearchInput
        value={text}
        onChange={(e) => setText(e.target.value)}
        placeholder="Search every book, e.g. water purification"
        aria-label="Search the library"
        data-testid="orbis-search"
      />
      {isError && <StatusMessage variant="error" message="The library could not be searched." />}
      {query && hits && hits.length === 0 && !isFetching && <p className={styles.muted}>Nothing in the library matches “{query}”.</p>}
      {query && hits && hits.length > 0 && <SearchResults hits={hits} />}
    </section>
  );
}
