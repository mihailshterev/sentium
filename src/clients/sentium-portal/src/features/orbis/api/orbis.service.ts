import { client } from "@/shared/api/client";
import { BASE_URL } from "@/shared/api/config";
import { pathIn, withQuery } from "@/shared/api/url";
import type {
  Book,
  BookDownload,
  CatalogEntry,
  CatalogFacets,
  CatalogFilter,
  CatalogStatus,
  LibrarySearchHit,
  LibraryStatus,
  MapFile,
  PagedResponse,
  Place,
} from "@/features/orbis/types/orbis";

const BASE = "/orbis";
const url = pathIn(BASE);

export const fetchLibraryStatus = (): Promise<LibraryStatus> => client.get<LibraryStatus>(`${BASE}/status`);

/** `all` (Sovereigns only) includes superseded, missing and invalid books. */
export const fetchBooks = (all = false): Promise<Book[]> => client.get<Book[]>(withQuery(`${BASE}/books`, { all }));

export const searchLibrary = (q: string, book?: string): Promise<LibrarySearchHit[]> =>
  client.get<LibrarySearchHit[]>(withQuery(`${BASE}/search`, { q, book, limit: 20 }));

/** Deletes the book's file and index (Sovereigns); an older build of the same book, if any, is served instead. */
export const deleteBook = (id: string): Promise<void> => client.delete<void>(url`/books/${id}`);

export const rescanLibrary = (): Promise<void> => client.post<void>(`${BASE}/books/rescan`, undefined);

export const bookIllustrationUrl = (id: string): string => `${BASE_URL}${url`/books/${id}/illustration`}`;

export const fetchCatalog = (filter: CatalogFilter): Promise<PagedResponse<CatalogEntry>> =>
  client.get<PagedResponse<CatalogEntry>>(withQuery(`${BASE}/catalog`, filter));

export const fetchCatalogStatus = (): Promise<CatalogStatus> => client.get<CatalogStatus>(`${BASE}/catalog/status`);

export const fetchCatalogFacets = (): Promise<CatalogFacets> => client.get<CatalogFacets>(`${BASE}/catalog/facets`);

/** Fetches the Kiwix catalog now; offline is reported in the returned status, not as an error. */
export const refreshCatalog = (): Promise<CatalogStatus> => client.post<CatalogStatus>(`${BASE}/catalog/refresh`, undefined);

export const catalogIllustrationUrl = (id: string): string => `${BASE_URL}${url`/catalog/${id}/illustration`}`;

export const fetchDownloads = (): Promise<BookDownload[]> => client.get<BookDownload[]>(`${BASE}/downloads`);

export const queueDownload = (catalogEntryId: string): Promise<BookDownload> =>
  client.post<BookDownload>(`${BASE}/downloads`, { catalogEntryId });

export type DownloadAction = "pause" | "resume" | "cancel";

export const changeDownload = (id: string, action: DownloadAction): Promise<BookDownload> =>
  client.post<BookDownload>(url`/downloads/${id}/${action}`, undefined);

const encodePath = (path: string) => path.split("/").map(encodeURIComponent).join("/");

/** The article page as kiwix renders it, through the signed-in, script-free reader proxy. */
export const articleContentUrl = (book: string, path: string): string =>
  `${BASE_URL}${BASE}/kiwix/content/${encodeURIComponent(book)}/${encodePath(path)}`;

/** The portal reader route for an article (the inverse of {@link articleFromContentPath}). */
export const readerPath = (book: string, path: string, anchor?: string): string =>
  `/orbis/read/${encodeURIComponent(book)}/${encodePath(path)}${anchor ? `#${encodeURIComponent(anchor)}` : ""}`;

const CONTENT_PREFIX = `${BASE_URL}${BASE}/kiwix/content/`;

/** Book and article of a proxied content URL path, or null for anything else (an external-link page, a stylesheet). */
export function articleFromContentPath(pathname: string): { book: string; path: string } | null {
  if (!pathname.startsWith(CONTENT_PREFIX)) return null;
  const rest = pathname.slice(CONTENT_PREFIX.length);
  const slash = rest.indexOf("/");
  if (slash <= 0) return null;
  return { book: decodeURIComponent(rest.slice(0, slash)), path: rest.slice(slash + 1).split("/").map(decodeURIComponent).join("/") };
}

export const fetchMaps = (): Promise<MapFile[]> => client.get<MapFile[]>(`${BASE}/maps`);

/** Places on `map` (the one on screen) and library articles with coordinates. */
export const findPlaces = (q: string, map: string): Promise<Place[]> => client.get<Place[]>(withQuery(`${BASE}/places`, { q, map, limit: 8 }));

export const fetchPlacesInBounds = ([west, south, east, north]: [number, number, number, number]): Promise<Place[]> =>
  client.get<Place[]>(withQuery(`${BASE}/places/in-bounds`, { west, south, east, north, limit: 200 }));
