import { Suspense } from "react";
import { Loader2 } from "lucide-react";
import { Outlet, useLocation } from "react-router";
import { CommandPalette } from "../components/command-palette/command-palette";
import { Navbar } from "../components/navbar/navbar";
import { Topbar } from "../components/topbar/topbar";
import { Companion, PHONE_QUERY, useCompanionRuntime } from "@/features/companion";
import { useVigilStream } from "@/features/vigil/hooks/useVigilStream";
import { useMediaQuery } from "@/shared/hooks/useMediaQuery";
import { useRealtimeConnection } from "@/shared/realtime";
import { CosmosBackground } from "@/shared/ui/cosmos-background";
import { useUiStore } from "@/shared/ui/state/ui-store";
import styles from "./layout.module.css";

export function Layout() {
  // The semantic map paints its own opaque canvas over everything, so there is nothing to animate behind it.
  const { pathname } = useLocation();
  const animatedBackground = useUiStore((s) => s.animatedBackground);
  const backgroundPaused = !animatedBackground || pathname.startsWith("/semantic-map");
  // The chat has no card, so its text reads straight off the background.
  const backgroundCalm = pathname.startsWith("/assistant");

  // Mounted here, above the routes, so the realtime stream, the Companion's state and its speech survive navigation.
  useRealtimeConnection();
  // Keeps health, incident and Device data live on every page that shows it (Home, the top bar, Vigil).
  useVigilStream();
  useCompanionRuntime();
  const isPhone = useMediaQuery(PHONE_QUERY);

  return (
    <div className={styles.layoutWrapper}>
      <CosmosBackground paused={backgroundPaused} calm={backgroundCalm} />
      <Navbar />
      <div className={styles.column}>
        <Topbar />
        <main className={styles.contentArea}>
          <Suspense
            fallback={
              <div className={styles.routeFallback} role="status" aria-label="Loading page">
                <Loader2 className="animate-spin" size={22} aria-hidden="true" />
              </div>
            }
          >
            <Outlet />
          </Suspense>
        </main>
      </div>
      {isPhone && <Companion placement="floating" />}
      <CommandPalette />
    </div>
  );
}
