import { useQuery, useQueryClient } from "@tanstack/react-query";
import { settingsKeys, settingsQueries } from "@/features/registry/api/registry.queries";
import { updateSettingsGroup } from "@/features/registry/api/registry.service";

/** One Registry settings group for a step form; saving updates the cache the Settings page and features share. */
export function useSettingsGroup<T extends object>(key: string, enabled = true) {
  const queryClient = useQueryClient();
  const query = useQuery({ ...settingsQueries.group<Partial<T>>(key), enabled, retry: false });

  const save = async (patch: Partial<T>) => {
    const envelope = await updateSettingsGroup<Partial<T>>(key, patch);
    queryClient.setQueryData(settingsKeys.group(key), envelope);
    return envelope;
  };

  return { value: query.data?.value, isLoading: query.isLoading, isError: query.isError, save };
}
