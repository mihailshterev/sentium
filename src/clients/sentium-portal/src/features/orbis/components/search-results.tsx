import { Link } from "react-router";
import type { LibrarySearchHit } from "@/features/orbis/types/orbis";
import styles from "../orbis.module.css";

interface SearchResultsProps {
  hits: LibrarySearchHit[];
}

export function SearchResults({ hits }: SearchResultsProps) {
  return (
    <ul className={styles.results} data-testid="orbis-results">
      {hits.map((hit) => (
        <li key={`${hit.book}/${hit.article}`}>
          <Link to={hit.link} className={styles.result} data-testid="orbis-result">
            <span className={styles.resultTitle}>{hit.title}</span>
            <span className={styles.resultBook}>{hit.bookTitle}</span>
            {hit.snippet && <p className={styles.resultSnippet}>{hit.snippet}</p>}
          </Link>
        </li>
      ))}
    </ul>
  );
}
