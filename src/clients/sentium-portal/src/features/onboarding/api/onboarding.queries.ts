import { queryOptions } from "@tanstack/react-query";
import { fetchOnboarding } from "./onboarding.service";

export const onboardingKeys = {
  state: () => ["onboarding"] as const,
};

export const onboardingQueries = {
  state: () => queryOptions({ queryKey: onboardingKeys.state(), queryFn: fetchOnboarding }),
};
