import type { MapColors } from "./map-style";
import type { TileWorkerRequest, TileWorkerResponse } from "./tile-messages";
import { TileRenderer, type RenderedTile, type TileRendererOptions } from "./tile-renderer";

export type TileCallback = (tile: RenderedTile | null) => void;

/** Paints tiles on request; `cancel` drops a request the map no longer needs (it was panned or zoomed away). */
export interface TileProvider {
  request(z: number, x: number, y: number, done: TileCallback): number;
  cancel(id: number): void;
  setColors(colors: MapColors): void;
  destroy(): void;
}

const MAX_WORKERS = 4;

/** Workers paint in parallel when the browser can (OffscreenCanvas); otherwise the page paints its own tiles. */
export function createTileProvider(options: TileRendererOptions): TileProvider {
  if (typeof Worker === "undefined" || typeof OffscreenCanvas === "undefined") return new PageTileProvider(options);
  const cores = typeof navigator !== "undefined" && navigator.hardwareConcurrency ? navigator.hardwareConcurrency : 2;
  return new WorkerTileProvider(options, Math.max(1, Math.min(MAX_WORKERS, cores - 1)));
}

class WorkerTileProvider implements TileProvider {
  private readonly workers: Worker[];
  private readonly maxZoom: number;
  private readonly pending = new Map<number, { done: TileCallback; worker: Worker }>();
  private nextId = 1;

  constructor(options: TileRendererOptions, count: number) {
    this.maxZoom = options.maxZoom;
    this.workers = Array.from({ length: count }, () => {
      const worker = new Worker(new URL("./tile-worker.ts", import.meta.url), { type: "module", name: "map-tiles" });
      worker.onmessage = this.onMessage;
      this.post(worker, { type: "init", options });
      return worker;
    });
  }

  request(z: number, x: number, y: number, done: TileCallback): number {
    const id = this.nextId++;
    const worker = this.workerFor(z, x, y);
    this.pending.set(id, { done, worker });
    this.post(worker, { type: "tile", id, z, x, y });
    return id;
  }

  cancel(id: number) {
    const request = this.pending.get(id);
    if (!request) return;
    this.pending.delete(id);
    this.post(request.worker, { type: "cancel", id });
  }

  setColors(colors: MapColors) {
    for (const worker of this.workers) this.post(worker, { type: "colors", colors });
  }

  destroy() {
    for (const worker of this.workers) worker.terminate();
    this.pending.clear();
  }

  private readonly onMessage = ({ data }: MessageEvent<TileWorkerResponse>) => {
    const request = this.pending.get(data.id);
    if (!request) {
      data.image?.close();
      return;
    }
    this.pending.delete(data.id);
    request.done(data.image ? { image: data.image, labels: data.labels } : null);
  };

  /** Tiles cut from the same archive tile (over-zoom) go to the same worker, which then decodes that tile once. */
  private workerFor(z: number, x: number, y: number): Worker {
    const depth = Math.max(0, z - this.maxZoom);
    const hash = ((x >> depth) * 73_856_093) ^ ((y >> depth) * 19_349_663) ^ ((z - depth) * 83_492_791);
    return this.workers[(hash >>> 0) % this.workers.length];
  }

  private post(worker: Worker, message: TileWorkerRequest) {
    worker.postMessage(message);
  }
}

class PageTileProvider implements TileProvider {
  private readonly renderer: TileRenderer;
  private readonly pending = new Map<number, TileCallback>();
  private nextId = 1;

  constructor(options: TileRendererOptions) {
    this.renderer = new TileRenderer(options, (size) => {
      const canvas = document.createElement("canvas");
      canvas.width = canvas.height = size;
      return canvas;
    });
  }

  request(z: number, x: number, y: number, done: TileCallback): number {
    const id = this.nextId++;
    this.pending.set(id, done);
    this.renderer
      .render(z, x, y, () => !this.pending.has(id))
      .catch(() => null)
      .then((tile) => {
        const callback = this.pending.get(id);
        this.pending.delete(id);
        if (callback) callback(tile);
        else tile?.image.close();
      });
    return id;
  }

  cancel(id: number) {
    this.pending.delete(id);
  }

  setColors(colors: MapColors) {
    this.renderer.setColors(colors);
  }

  destroy() {
    this.pending.clear();
  }
}
