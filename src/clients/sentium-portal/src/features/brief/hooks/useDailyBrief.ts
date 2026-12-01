import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { briefKeys, briefQueries } from "@/features/brief/api/brief.queries";
import { regenerateTodayBrief } from "@/features/brief/api/brief.service";
import type { DailyBrief } from "@/features/brief/types/brief";
import { ApiError } from "@/shared/api/client";
import { useFallbackPollInterval, REALTIME_TOPICS, useRealtimeInvalidate } from "@/shared/realtime";

/** While a brief is being written, in case its realtime event is missed. */
const GENERATING_POLL_MS = 5_000;

export function useDailyBrief() {
  const fallbackPoll = useFallbackPollInterval();
  useRealtimeInvalidate(REALTIME_TOPICS.dailyBrief, [briefKeys.today()]);

  const { data, isLoading, error } = useQuery({
    ...briefQueries.today(),
    refetchInterval: (query) => (query.state.data?.state === "Generating" ? GENERATING_POLL_MS : fallbackPoll),
  });

  return { brief: data, isLoading, error };
}

export function useRegenerateBrief() {
  const queryClient = useQueryClient();

  const markGenerating = () =>
    queryClient.setQueryData<DailyBrief>(briefKeys.today(), (brief) => (brief ? { ...brief, state: "Generating" } : brief));

  const mutation = useMutation({
    mutationFn: regenerateTodayBrief,
    onSuccess: markGenerating,
    onError: (error) => {
      // 409: one is already being written, so the card should show that.
      if (error instanceof ApiError && error.status === 409) {
        markGenerating();
      }
      void queryClient.invalidateQueries({ queryKey: briefKeys.today() });
    },
  });

  return { regenerate: () => mutation.mutate(), isRequesting: mutation.isPending };
}
