import type { ReactNode } from "react";
import { Navigate } from "react-router";
import { useOnboardingState } from "../hooks/useOnboarding";

/**
 * Sends a user with an unfinished welcome flow to it before the portal itself. Fails open: when the flow's state
 * cannot be read the portal shows as usual, so a broken endpoint never locks anyone out.
 */
export function OnboardingGate({ children }: { children: ReactNode }) {
  const { data, isPending, isError } = useOnboardingState();

  if (isPending && !isError) {
    return null;
  }

  if (data && !data.isComplete) {
    return <Navigate to="/onboarding" replace />;
  }

  return <>{children}</>;
}
