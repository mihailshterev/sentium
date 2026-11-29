import { useNavigate } from "react-router";
import { RotateCcw } from "lucide-react";
import { Button } from "@/shared/ui/button";
import { useOnboardingActions } from "../hooks/useOnboarding";

/** Profile: starts the welcome flow over and opens it. */
export function ReplayWelcomeButton() {
  const navigate = useNavigate();
  const { restart, isRestarting } = useOnboardingActions();

  const replay = async () => {
    await restart();
    navigate("/onboarding");
  };

  return (
    <Button
      variant="secondary"
      size="sm"
      icon={<RotateCcw size={14} aria-hidden="true" />}
      loading={isRestarting}
      onClick={() => void replay()}
    >
      Replay welcome
    </Button>
  );
}
