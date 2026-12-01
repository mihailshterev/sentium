import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { orbisKeys, orbisQueries } from "@/features/orbis/api/orbis.queries";
import { changeDownload, deleteBook, queueDownload, refreshCatalog, rescanLibrary, type DownloadAction } from "@/features/orbis/api/orbis.service";
import type { CatalogFilter } from "@/features/orbis/types/orbis";
import { useFallbackPollInterval, REALTIME_TOPICS, useRealtimeInvalidate } from "@/shared/realtime";

const RESCAN_REFRESH_MS = 2_000;
const LIBRARY_KEYS = [orbisKeys.all] as const;

/** Books, the catalog and downloads change in the background; every change (and download progress) is announced. */
function useLibraryRealtime() {
  useRealtimeInvalidate(REALTIME_TOPICS.library, LIBRARY_KEYS);
}

export function useLibraryStatus() {
  useLibraryRealtime();
  return useQuery(orbisQueries.status());
}

/** The library can be used: set up and switched on. Undefined while the status loads. */
export function useLibraryAvailable() {
  const query = useLibraryStatus();
  const available = query.data ? query.data.configured && query.data.enabled : undefined;
  return { ...query, available };
}

export function useBooks(all: boolean, enabled = true) {
  const fallbackPoll = useFallbackPollInterval();
  useLibraryRealtime();
  return useQuery({ ...orbisQueries.books(all), enabled, refetchInterval: fallbackPoll });
}

export function useLibrarySearch(q: string, book?: string) {
  const query = q.trim();
  return useQuery({
    ...orbisQueries.search(query, book),
    enabled: query.length > 0,
    placeholderData: keepPreviousData,
  });
}

/** The scan runs in the background; the lists are refetched a moment later to show what it found. */
export function useRescanLibrary() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: rescanLibrary,
    onSuccess: () => {
      window.setTimeout(() => void queryClient.invalidateQueries({ queryKey: orbisKeys.all }), RESCAN_REFRESH_MS);
    },
  });
}

export function useDeleteBook() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: deleteBook,
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: orbisKeys.all }),
  });
}

export function useCatalog(filter: CatalogFilter) {
  useLibraryRealtime();
  return useQuery({ ...orbisQueries.catalog(filter), placeholderData: keepPreviousData });
}

export function useCatalogStatus() {
  return useQuery(orbisQueries.catalogStatus());
}

export function useCatalogFacets() {
  return useQuery(orbisQueries.catalogFacets());
}

export function useRefreshCatalog() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: refreshCatalog,
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: orbisKeys.all }),
  });
}

export function useDownloads() {
  const fallbackPoll = useFallbackPollInterval();
  useLibraryRealtime();
  return useQuery({ ...orbisQueries.downloads(), refetchInterval: fallbackPoll });
}

export function useQueueDownload() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: queueDownload,
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: orbisKeys.all }),
  });
}

export function useChangeDownload() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ id, action }: { id: string; action: DownloadAction }) => changeDownload(id, action),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: orbisKeys.all }),
  });
}
