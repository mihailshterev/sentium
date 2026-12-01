import { decodeTile, type Layer } from "./mvt";
import type { MapColors } from "./map-style";
import { PmTilesSource, TileType } from "./pmtiles";
import { paintVectorTile, TILE_SIZE, type LabelCandidate, type SubTile, type TileCanvas } from "./tile-painter";

export interface TileRendererOptions {
  fileName: string;
  tileType: number;
  maxZoom: number;
  pixelRatio: number;
  colors: MapColors;
}

export interface RenderedTile {
  image: ImageBitmap;
  labels: LabelCandidate[];
}

/** Decoded archive tiles kept for over-zoom, where one archive tile is painted as many map tiles. */
const MAX_CACHED_SOURCES = 48;

/**
 * Reads, decodes and paints map tiles. Runs inside a tile worker (the normal case) or, where workers or
 * OffscreenCanvas are missing, on the page itself.
 */
export class TileRenderer {
  private readonly options: TileRendererOptions;
  private readonly source: PmTilesSource;
  private readonly createCanvas: (size: number) => TileCanvas;
  private readonly sources = new Map<string, Promise<Layer[] | ArrayBuffer | null>>();
  private colors: MapColors;

  constructor(options: TileRendererOptions, createCanvas: (size: number) => TileCanvas) {
    this.options = options;
    this.colors = options.colors;
    this.source = new PmTilesSource(options.fileName);
    this.createCanvas = createCanvas;
  }

  setColors(colors: MapColors) {
    this.colors = colors;
  }

  /** Null where the archive has no tile, or when `isCancelled` says the tile is no longer wanted. */
  async render(z: number, x: number, y: number, isCancelled: () => boolean): Promise<RenderedTile | null> {
    const depth = Math.max(0, z - this.options.maxZoom);
    const sourceX = x >> depth;
    const sourceY = y >> depth;
    const sub: SubTile = { depth, x: x - (sourceX << depth), y: y - (sourceY << depth) };

    const data = await this.sourceTile(z - depth, sourceX, sourceY);
    if (!data || isCancelled()) return null;

    const size = TILE_SIZE * this.options.pixelRatio;
    if (Array.isArray(data)) {
      const canvas = this.createCanvas(size);
      const labels = paintVectorTile(canvas, data, z, this.colors, this.options.pixelRatio, sub);
      return { image: await toBitmap(canvas), labels };
    }

    const bitmap = await createImageBitmap(new Blob([data]));
    if (sub.depth === 0) return { image: bitmap, labels: [] };

    const canvas = this.createCanvas(size);
    const part = bitmap.width / 2 ** sub.depth;
    (canvas.getContext("2d") as CanvasDrawImage | null)?.drawImage(bitmap, sub.x * part, sub.y * part, part, part, 0, 0, size, size);
    bitmap.close();
    return { image: await toBitmap(canvas), labels: [] };
  }

  private sourceTile(z: number, x: number, y: number): Promise<Layer[] | ArrayBuffer | null> {
    const key = `${z}/${x}/${y}`;
    let source = this.sources.get(key);
    if (source) {
      // Re-inserting keeps the map in least-recently-used order.
      this.sources.delete(key);
    } else {
      source = this.source.getTile(z, x, y).then((bytes) => (bytes && this.options.tileType === TileType.Mvt ? decodeTile(bytes) : bytes));
      source.catch(() => this.sources.delete(key));
    }
    this.sources.set(key, source);
    if (this.sources.size > MAX_CACHED_SOURCES) this.sources.delete(this.sources.keys().next().value!);
    return source;
  }
}

function toBitmap(canvas: TileCanvas): Promise<ImageBitmap> | ImageBitmap {
  return "transferToImageBitmap" in canvas ? canvas.transferToImageBitmap() : createImageBitmap(canvas);
}
