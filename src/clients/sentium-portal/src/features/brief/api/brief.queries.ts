import { queryOptions } from "@tanstack/react-query";
import { fetchTodayBrief } from "./brief.service";

export const briefKeys = {
  all: ["daily-brief"] as const,
  today: () => [...briefKeys.all, "today"] as const,
};

export const briefQueries = {
  today: () => queryOptions({ queryKey: briefKeys.today(), queryFn: () => fetchTodayBrief() }),
};
