import { queryOptions } from "@tanstack/react-query";
import type { CatalogFilter } from "../types/orbis";
import {
  fetchBooks,
  fetchCatalog,
  fetchCatalogFacets,
  fetchCatalogStatus,
  fetchDownloads,
  fetchLibraryStatus,
  searchLibrary,
} from "./orbis.service";

export const orbisKeys = {
  all: ["orbis"] as const,
  status: () => [...orbisKeys.all, "status"] as const,
  books: (all: boolean) => [...orbisKeys.all, "books", all] as const,
  search: (q: string, book?: string) => [...orbisKeys.all, "search", q, book ?? ""] as const,
  catalog: (filter: CatalogFilter) => [...orbisKeys.all, "catalog", filter] as const,
  catalogStatus: () => [...orbisKeys.all, "catalog-status"] as const,
  catalogFacets: () => [...orbisKeys.all, "catalog-facets"] as const,
  downloads: () => [...orbisKeys.all, "downloads"] as const,
};

export const orbisQueries = {
  status: () => queryOptions({ queryKey: orbisKeys.status(), queryFn: () => fetchLibraryStatus() }),
  books: (all: boolean) => queryOptions({ queryKey: orbisKeys.books(all), queryFn: () => fetchBooks(all) }),
  search: (q: string, book?: string) =>
    queryOptions({ queryKey: orbisKeys.search(q, book), queryFn: () => searchLibrary(q, book), staleTime: 60_000 }),
  catalog: (filter: CatalogFilter) => queryOptions({ queryKey: orbisKeys.catalog(filter), queryFn: () => fetchCatalog(filter) }),
  catalogStatus: () => queryOptions({ queryKey: orbisKeys.catalogStatus(), queryFn: () => fetchCatalogStatus() }),
  catalogFacets: () => queryOptions({ queryKey: orbisKeys.catalogFacets(), queryFn: () => fetchCatalogFacets() }),
  downloads: () => queryOptions({ queryKey: orbisKeys.downloads(), queryFn: () => fetchDownloads() }),
};
