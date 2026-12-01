/**
 * A map tile worker: fetches, decodes and paints tiles off the page's main thread and hands back finished bitmaps, so
 * panning and zooming stay smooth however dense the tiles are.
 */
import type { TileWorkerRequest, TileWorkerResponse } from "./tile-messages";
import { TileRenderer } from "./tile-renderer";

interface WorkerScope {
  onmessage: ((event: MessageEvent<TileWorkerRequest>) => void) | null;
  postMessage(message: TileWorkerResponse, transfer?: Transferable[]): void;
}

const scope = self as unknown as WorkerScope;
const cancelled = new Set<number>();
let renderer: TileRenderer | null = null;

scope.onmessage = ({ data }) => {
  switch (data.type) {
    case "init":
      renderer = new TileRenderer(data.options, (size) => new OffscreenCanvas(size, size));
      break;
    case "colors":
      renderer?.setColors(data.colors);
      break;
    case "cancel":
      cancelled.add(data.id);
      break;
    case "tile":
      void renderTile(data.id, data.z, data.x, data.y);
      break;
  }
};

async function renderTile(id: number, z: number, x: number, y: number) {
  let tile = null;
  try {
    tile = renderer ? await renderer.render(z, x, y, () => cancelled.has(id)) : null;
  } catch {
    // A tile that cannot be read stays empty; the map around it still draws.
  }
  cancelled.delete(id);

  if (tile) scope.postMessage({ type: "tile", id, image: tile.image, labels: tile.labels }, [tile.image]);
  else scope.postMessage({ type: "tile", id, image: null, labels: [] });
}
