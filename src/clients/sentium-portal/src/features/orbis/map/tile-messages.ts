import type { MapColors } from "./map-style";
import type { LabelCandidate } from "./tile-painter";
import type { TileRendererOptions } from "./tile-renderer";

export type TileWorkerRequest =
  | { type: "init"; options: TileRendererOptions }
  | { type: "colors"; colors: MapColors }
  | { type: "tile"; id: number; z: number; x: number; y: number }
  | { type: "cancel"; id: number };

/** `image` is null where the archive has no tile, the tile was cancelled, or it could not be read. */
export interface TileWorkerResponse {
  type: "tile";
  id: number;
  image: ImageBitmap | null;
  labels: LabelCandidate[];
}
