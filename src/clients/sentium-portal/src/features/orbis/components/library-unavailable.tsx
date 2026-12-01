import { Link } from "react-router";
import { Library } from "lucide-react";
import { useRole } from "@/shared/auth/hooks/useRole";
import { buttonClass } from "@/shared/ui/button";
import { EmptyState } from "@/shared/ui/empty-state";
import type { LibraryStatus } from "@/features/orbis/types/orbis";

/** What every library page shows while the library is not set up or a Sovereign has switched it off. */
export function LibraryUnavailable({ status }: { status: LibraryStatus }) {
  const { isSovereign } = useRole();

  if (!status.configured) {
    return (
      <EmptyState
        icon={<Library />}
        title="The offline library is not set up"
        hint="Add docker-compose.orbis.yml to COMPOSE_FILE in .env (or switch the library on in the setup wizard) and restart Sentium. Books are Kiwix ZIM files; a full English Wikipedia needs about 110 GB."
      />
    );
  }

  return (
    <EmptyState
      icon={<Library />}
      title="The offline library is switched off"
      hint={isSovereign ? "Its books stay on disk. Switch it back on in Settings." : "A Sovereign has switched it off; its books stay on disk."}
      action={
        isSovereign ? (
          <Link to="/settings/library" className={buttonClass({ variant: "primary" })}>
            Open library settings
          </Link>
        ) : undefined
      }
    />
  );
}
