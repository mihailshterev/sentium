import { useQuery } from "@tanstack/react-query";
import { sandboxKeys, sandboxQueries } from "@/features/sandbox/api/sandbox.queries";
import { useFallbackPollInterval, REALTIME_TOPICS, useRealtimeInvalidate } from "@/shared/realtime";

const STATS_KEYS = [sandboxKeys.stats()] as const;

export const useSandboxStats = () => {
  const fallbackPoll = useFallbackPollInterval();
  useRealtimeInvalidate(REALTIME_TOPICS.sandboxExecutions, STATS_KEYS);
  const { data, isLoading, error, refetch } = useQuery({
    ...sandboxQueries.stats(),
    refetchInterval: fallbackPoll,
    retry: false,
  });

  return { stats: data ?? null, isLoading, error, refetch };
};
