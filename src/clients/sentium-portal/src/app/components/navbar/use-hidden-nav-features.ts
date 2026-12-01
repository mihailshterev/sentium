import { useMemo } from "react";
import { useLibraryStatus } from "@/features/orbis/hooks/useOrbis";
import type { NavFeature } from "./nav-config";

/**
 * The optional features whose links the sidebar and command palette leave out: the library while it is not set up or
 * switched off. While the status loads (or cannot be read) nothing is hidden, so links never flicker away.
 */
export function useHiddenNavFeatures(): ReadonlySet<NavFeature> {
  const { data: library } = useLibraryStatus();
  const libraryHidden = library !== undefined && !(library.configured && library.enabled);

  return useMemo(() => new Set<NavFeature>(libraryHidden ? ["library"] : []), [libraryHidden]);
}
