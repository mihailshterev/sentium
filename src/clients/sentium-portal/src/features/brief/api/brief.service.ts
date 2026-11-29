import { client } from "@/shared/api/client";
import type { DailyBrief } from "@/features/brief/types/brief";

const BASE = "/aurora/brief";

export const fetchTodayBrief = (): Promise<DailyBrief> => client.get<DailyBrief>(`${BASE}/today`);

export const regenerateTodayBrief = (): Promise<void> => client.post<void>(`${BASE}/today/regenerate`, undefined);
