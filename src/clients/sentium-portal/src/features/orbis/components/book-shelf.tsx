import { Link } from "react-router";
import { BookOpen, Download, Trash2 } from "lucide-react";
import { Badge } from "@/shared/ui/badge";
import { Button, buttonClass } from "@/shared/ui/button";
import { bookIllustrationUrl, readerPath } from "@/features/orbis/api/orbis.service";
import type { Book, BookStatus } from "@/features/orbis/types/orbis";
import { formatSize } from "@/features/orbis/utils/format";
import { formatRelativeTime } from "@/shared/utils/formatters";
import styles from "../orbis.module.css";

interface BookShelfProps {
  books: Book[];
  /** Manage mode (Sovereigns): cards get Open and Delete buttons instead of being links themselves. */
  onDelete?: (book: Book) => void;
  /** Manage mode: books with a newer build in the catalog get an Update button. */
  onUpdate?: (book: Book) => void;
}

const STATUS_TONE: Record<BookStatus, "neutral" | "info" | "warning" | "danger"> = {
  Active: "neutral",
  Superseded: "neutral",
  Missing: "warning",
  Invalid: "danger",
  Verifying: "info",
  Corrupt: "danger",
};

const STATUS_LABEL: Record<BookStatus, string> = {
  Active: "active",
  Superseded: "older version",
  Missing: "file missing",
  Invalid: "unreadable",
  Verifying: "checking",
  Corrupt: "damaged",
};

const numberFormat = new Intl.NumberFormat();

/** The books in the library; only active ones open in the reader. */
export function BookShelf({ books, onDelete, onUpdate }: BookShelfProps) {
  return (
    <ul className={styles.shelf} data-testid="orbis-shelf">
      {books.map((book) => (
        <li key={book.id}>
          {onDelete ? (
            <div className={styles.book} data-testid="orbis-book">
              <BookContent
                book={book}
                actions={
                  <span className={styles.bookActions}>
                    {book.update && !book.update.downloadId && onUpdate && (
                      <Button size="sm" variant="primary" icon={<Download size={14} />} onClick={() => onUpdate(book)} data-testid="orbis-book-update">
                        Update to {book.update.date?.slice(0, 7) ?? "newer build"} ({formatSize(book.update.sizeBytes)})
                      </Button>
                    )}
                    {book.status === "Active" && (
                      <Link to={readerPath(book.slug, "")} className={buttonClass({ variant: "secondary", size: "sm" })}>
                        Open
                      </Link>
                    )}
                    <Button size="sm" variant="ghost" icon={<Trash2 size={14} />} onClick={() => onDelete(book)} data-testid="orbis-book-delete">
                      Delete
                    </Button>
                  </span>
                }
              />
            </div>
          ) : book.status === "Active" ? (
            <Link to={readerPath(book.slug, "")} className={styles.book} data-testid="orbis-book">
              <BookContent book={book} />
            </Link>
          ) : (
            <div className={styles.book} data-testid="orbis-book">
              <BookContent book={book} />
            </div>
          )}
        </li>
      ))}
    </ul>
  );
}

/** Meaning search works per book once its intros are indexed; keyword search works from the start. */
function IndexBadge({ book }: { book: Book }) {
  if (book.indexState === "Completed") return null;
  if (book.indexState === "Unsupported") return <Badge tone="neutral" title="This archive's format cannot be indexed for meaning search">keyword search only</Badge>;
  if (book.indexState === "Failed") return <Badge tone="warning" title="Indexing for meaning search failed">not indexed</Badge>;
  const percent = book.indexTotal > 0 ? Math.floor((book.indexedArticles / book.indexTotal) * 100) : 0;
  return (
    <Badge tone="info" title="Indexing intros for search by meaning; keyword search already works">
      {book.indexState === "Running" ? `indexing ${percent}%` : "index queued"}
    </Badge>
  );
}

function BookContent({ book, actions }: { book: Book; actions?: React.ReactNode }) {
  return (
    <>
      {book.hasIllustration ? (
        <img className={styles.bookIcon} src={bookIllustrationUrl(book.id)} alt="" loading="lazy" />
      ) : (
        <span className={styles.bookIconPlaceholder} aria-hidden="true">
          <BookOpen size={20} />
        </span>
      )}
      <span className={styles.bookBody}>
        <span className={styles.bookTitle}>{book.title}</span>
        {book.description && <p className={styles.bookDescription}>{book.description}</p>}
        <span className={styles.bookMeta}>
          {[
            `${numberFormat.format(book.articleCount)} articles`,
            book.language,
            book.date?.slice(0, 7),
            formatSize(book.sizeBytes),
            book.lastVerifiedAt && `verified ${formatRelativeTime(book.lastVerifiedAt)}`,
          ]
            .filter(Boolean)
            .join(" · ")}
        </span>
        <span className={styles.bookBadges}>
          {!book.fullTextSearch && <Badge tone="neutral">titles only</Badge>}
          {book.status !== "Active" && <Badge tone={STATUS_TONE[book.status]}>{STATUS_LABEL[book.status]}</Badge>}
          {book.status === "Active" && <IndexBadge book={book} />}
          {book.update?.downloadId && <Badge tone="accent">updating</Badge>}
        </span>
        {book.lastError && book.status !== "Active" && <p className={styles.bookError}>{book.lastError}</p>}
        {actions}
      </span>
    </>
  );
}
