export type BookStatus = "Active" | "Superseded" | "Missing" | "Invalid" | "Verifying" | "Corrupt";
export type BookSource = "Sideloaded" | "Catalog";
export type IntroIndexState = "Pending" | "Running" | "Completed" | "Unsupported" | "Failed";

export interface LibraryStatus {
  configured: boolean;
  /** False while a Sovereign has switched the library off (Settings, Offline library). */
  enabled: boolean;
  serverReachable: boolean;
  activeBooks: number;
  totalArticles: number;
}

export interface Book {
  id: string;
  /** Stable, dateless name; also the name kiwix serves the book under in reader URLs. */
  slug: string;
  fileName: string;
  title: string;
  description: string;
  language: string;
  flavour: string;
  date: string | null;
  articleCount: number;
  mediaCount: number;
  sizeBytes: number;
  hasIllustration: boolean;
  fullTextSearch: boolean;
  status: BookStatus;
  source: BookSource;
  lastError: string | null;
  addedAt: string;
  /** When the archive's checksum last matched; null until the first integrity check. */
  lastVerifiedAt: string | null;
  /** The meaning-search index of the book's article intros; null until indexing starts. */
  indexState: IntroIndexState | null;
  indexedArticles: number;
  indexTotal: number;
  /** A newer build of this book in the cached catalog (Sovereign view only); refresh the catalog to look again. */
  update: BookUpdate | null;
}

export interface BookUpdate {
  catalogEntryId: string;
  date: string | null;
  sizeBytes: number;
  /** Set while the update is downloading. */
  downloadId: string | null;
}

export interface LibrarySearchHit {
  book: string;
  bookTitle: string;
  /** The article's path inside the book. */
  article: string;
  title: string;
  snippet: string;
  /** Portal link to the reader, e.g. /orbis/read/{book}/{article}. */
  link: string;
}

export type CatalogInstallState = "NotInstalled" | "Installed" | "UpdateAvailable" | "Downloading";
export type DownloadState = "Queued" | "Running" | "Verifying" | "Paused" | "Completed" | "Failed" | "Cancelled";

export interface CatalogEntry {
  id: string;
  name: string;
  flavour: string;
  title: string;
  summary: string;
  language: string;
  category: string;
  articleCount: number;
  mediaCount: number;
  date: string | null;
  sizeBytes: number;
  hasIllustration: boolean;
  install: CatalogInstallState;
  /** Build date of the installed version of the same book, when there is one. */
  installedDate: string | null;
  downloadId: string | null;
}

export interface CatalogStatus {
  refreshedAt: string | null;
  lastAttemptAt: string | null;
  /** Set when the last attempt failed (typically offline); the cached catalog is the one from refreshedAt. */
  lastError: string | null;
  entryCount: number;
}

export interface CatalogFacet {
  value: string;
  count: number;
}

export interface CatalogFacets {
  languages: CatalogFacet[];
  categories: CatalogFacet[];
}

export interface CatalogFilter {
  q?: string;
  language?: string;
  category?: string;
  page: number;
  pageSize: number;
}

export interface PagedResponse<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface BookDownload {
  id: string;
  catalogEntryId: string;
  name: string;
  flavour: string;
  title: string;
  language: string;
  date: string | null;
  fileName: string | null;
  totalBytes: number;
  downloadedBytes: number;
  state: DownloadState;
  attempts: number;
  lastError: string | null;
  isUpdate: boolean;
  createdAt: string;
  updatedAt: string;
  completedAt: string | null;
}

export interface MapFile {
  name: string;
  fileName: string;
  sizeBytes: number;
  tileType: "Unknown" | "Mvt" | "Png" | "Jpeg" | "Webp" | "Avif";
  tileCompression: number;
  minZoom: number;
  maxZoom: number;
  /** West, south, east, north. */
  bounds: [number, number, number, number];
  center: [number, number];
  centerZoom: number;
  /** Serves the archive with range support (relative to the site root). */
  url: string;
  /** Null until the map's place names are being read (a new map waits up to a minute). */
  placeIndex: "Running" | "Completed" | "Unsupported" | "Failed" | null;
  placeCount: number;
}

/**
 * A named place from the map itself (kind country, region, locality, macrohood or neighbourhood), or a library article
 * with coordinates (kind "article", with `link` opening it in the reader).
 */
export interface Place {
  title: string;
  /** The name in the local script (София) when the title is the English one. */
  localName: string | null;
  kind: string;
  /** city, town, village… where the map says. */
  kindDetail: string | null;
  latitude: number;
  longitude: number;
  /** The zoom that frames it: a country whole, a village close up. */
  zoom: number;
  book: string | null;
  article: string | null;
  link: string | null;
}
