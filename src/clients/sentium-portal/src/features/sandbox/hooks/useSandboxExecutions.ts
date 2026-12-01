import { useEffect, useState } from "react";
import { fetchExecutions } from "@/features/sandbox/api/sandbox.service";
import { sandboxKeys } from "@/features/sandbox/api/sandbox.queries";
import { useInfiniteList } from "@/shared/hooks/useInfiniteList";
import { useFallbackPollInterval, REALTIME_TOPICS, useRealtimeInvalidate } from "@/shared/realtime";
import type { SandboxExecutionLog, SandboxLanguage, SandboxStatusFilter } from "@/features/sandbox/types/sandbox";

const SANDBOX_KEYS = [sandboxKeys.executions(), sandboxKeys.stats()] as const;
const DEFAULT_PAGE_SIZE = 20;
const SEARCH_DEBOUNCE = 300;

export const useSandboxExecutions = (pageSize = DEFAULT_PAGE_SIZE) => {
  const fallbackPoll = useFallbackPollInterval();
  const [status, setStatus] = useState<SandboxStatusFilter | null>(null);
  const [language, setLanguage] = useState<SandboxLanguage | null>(null);
  const [search, setSearch] = useState("");
  const [debouncedSearch, setDebouncedSearch] = useState("");

  useEffect(() => {
    const id = setTimeout(() => setDebouncedSearch(search), SEARCH_DEBOUNCE);
    return () => clearTimeout(id);
  }, [search]);

  useRealtimeInvalidate(REALTIME_TOPICS.sandboxExecutions, SANDBOX_KEYS);

  const list = useInfiniteList<SandboxExecutionLog>(
    sandboxKeys.executionList(pageSize, status, language, debouncedSearch),
    (page, ps) =>
      fetchExecutions({
        page,
        pageSize: ps,
        status: status ?? undefined,
        language: language ?? undefined,
        search: debouncedSearch || undefined,
      }),
    { refetchInterval: fallbackPoll, pageSize },
  );

  return {
    executions: list.items,
    totalCount: list.totalCount,
    hasMore: list.hasMore,
    loadMore: list.loadMore,
    isLoadingMore: list.isLoadingMore,
    status,
    setStatus,
    language,
    setLanguage,
    search,
    setSearch,
    isLoading: list.isLoading,
    isFetching: list.isFetching,
    error: list.error,
    refetch: list.refetch,
  };
};
