import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useInfiniteList } from "@/shared/hooks/useInfiniteList";
import { useFallbackPollInterval, REALTIME_TOPICS, useRealtimeInvalidate } from "@/shared/realtime";
import * as api from "../api/inventory.service";
import { inventoryKeys, inventoryQueries } from "../api/inventory.queries";
import type { AssetFilters, AttachmentKind, SaveAssetPayload, SaveLocationPayload } from "../types/inventory";

const ASSET_PAGE_SIZE = 30;

function useInvalidateInventory() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: inventoryKeys.all });
}

export function useLocations() {
  const query = useQuery(inventoryQueries.locations());
  return {
    locations: query.data ?? [],
    isLoading: query.isLoading,
    isError: query.isError,
  };
}

export function useLocationMutations() {
  const invalidate = useInvalidateInventory();

  const create = useMutation({
    mutationFn: (payload: SaveLocationPayload) => api.createLocation(payload),
    onSuccess: invalidate,
  });
  const update = useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: SaveLocationPayload }) => api.updateLocation(id, payload),
    onSuccess: invalidate,
  });
  const remove = useMutation({
    mutationFn: ({ id, moveContentsTo }: { id: string; moveContentsTo?: string | null }) =>
      api.deleteLocation(id, moveContentsTo),
    onSuccess: invalidate,
  });

  return { create, update, remove };
}

export function useAssetSearch(filters: AssetFilters) {
  const list = useInfiniteList(
    inventoryKeys.assets(filters),
    (page, pageSize) => api.searchAssets(filters, page, pageSize),
    { pageSize: ASSET_PAGE_SIZE },
  );
  return {
    assets: list.items,
    totalCount: list.totalCount,
    isLoading: list.isLoading,
    isError: !!list.error,
    hasMore: list.hasMore,
    loadMore: list.loadMore,
    isLoadingMore: list.isLoadingMore,
  };
}

export function useAsset(id: string | undefined) {
  const fallbackPoll = useFallbackPollInterval();
  // The knowledge-base sync reports when it finishes; the poll while pending only covers a missed event.
  useRealtimeInvalidate(REALTIME_TOPICS.inventoryKnowledge, [inventoryKeys.all]);

  const query = useQuery({
    ...inventoryQueries.asset(id ?? ""),
    enabled: !!id,
    refetchInterval: (q) => (q.state.data?.knowledgeStatus === "Pending" ? fallbackPoll : false),
  });
  return { asset: query.data ?? null, isLoading: query.isLoading, error: query.error };
}

export function useAssetMutations() {
  const invalidate = useInvalidateInventory();

  const create = useMutation({
    mutationFn: (payload: SaveAssetPayload) => api.createAsset(payload),
    onSuccess: invalidate,
  });
  const update = useMutation({
    mutationFn: ({ id, payload }: { id: string; payload: SaveAssetPayload }) => api.updateAsset(id, payload),
    onSuccess: invalidate,
  });
  const remove = useMutation({ mutationFn: (id: string) => api.deleteAsset(id), onSuccess: invalidate });
  const retrySync = useMutation({ mutationFn: (id: string) => api.requestKnowledgeSync(id), onSuccess: invalidate });

  return { create, update, remove, retrySync };
}

export function useAttachmentMutations(assetId: string) {
  const invalidate = useInvalidateInventory();

  const upload = useMutation({
    mutationFn: ({ file, kind }: { file: File; kind: AttachmentKind }) => api.uploadAttachment(assetId, file, kind),
    onSuccess: invalidate,
  });
  const remove = useMutation({
    mutationFn: (attachmentId: string) => api.deleteAttachment(assetId, attachmentId),
    onSuccess: invalidate,
  });

  return { upload, remove };
}

export function useTaxonomy() {
  const tags = useQuery(inventoryQueries.tags());
  const categories = useQuery(inventoryQueries.categories());
  return {
    tags: tags.data ?? [],
    categories: categories.data ?? [],
  };
}

/** The JSON export behind the printable view: a snapshot, so it is not refetched when the window regains focus. */
export function useInventoryExport(filters: AssetFilters, includePrivate: boolean) {
  const query = useQuery({ ...inventoryQueries.export(filters, includePrivate), refetchOnWindowFocus: false });
  return { data: query.data ?? null, isLoading: query.isLoading, error: query.error };
}
