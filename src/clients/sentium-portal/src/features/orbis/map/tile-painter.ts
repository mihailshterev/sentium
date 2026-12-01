import type { Layer } from "./mvt";
import { fillFor, labelFor, lineFor, type LabelStyle, type MapColors } from "./map-style";

/** Tiles are painted at this size (CSS pixels, times the device pixel ratio) and scaled between zoom levels. */
export const TILE_SIZE = 512;

/** Painting order: surfaces first, then lines; labels are drawn by the engine across tiles. */
const FILL_LAYERS = ["earth", "landcover", "landuse", "natural", "water", "buildings"];
const LINE_LAYERS = ["water", "transit", "roads", "boundaries"];

export interface LabelCandidate {
  text: string;
  /** In tile pixels (0..TILE_SIZE). */
  x: number;
  y: number;
  style: LabelStyle;
}

/** A canvas in the page or in a worker: both draw the same way. */
export type TileCanvas = HTMLCanvasElement | OffscreenCanvas;
type Context2D = CanvasRenderingContext2D | OffscreenCanvasRenderingContext2D;

export interface SubTile {
  depth: number;
  x: number;
  y: number;
}

/**
 * Paints a vector tile onto `canvas` (TILE_SIZE × pixelRatio square) and returns its label candidates. For over-zoom
 * (the map is deeper than the archive's max zoom), `layers` belong to an ancestor tile and `sub` selects the part of
 * it this tile covers: scale 2^depth, offset in sub-tiles.
 */
export function paintVectorTile(
  canvas: TileCanvas,
  layers: Layer[],
  zoom: number,
  colors: MapColors,
  pixelRatio: number,
  sub: SubTile = { depth: 0, x: 0, y: 0 },
): LabelCandidate[] {
  const context = canvas.getContext("2d") as Context2D | null;
  if (!context) return [];

  const factor = 2 ** sub.depth;
  const toPixel = (extent: number) => (TILE_SIZE * factor) / extent;
  const shiftX = -sub.x * TILE_SIZE;
  const shiftY = -sub.y * TILE_SIZE;

  context.scale(pixelRatio, pixelRatio);

  // Land ("earth") is painted over a sea background. Painting the sea into the tile, rather than under it on every
  // frame, makes the tile opaque and cheap to draw.
  context.fillStyle = colors.water;
  context.fillRect(0, 0, TILE_SIZE, TILE_SIZE);
  context.lineJoin = "round";
  context.lineCap = "round";

  const byName = new Map(layers.map((l) => [l.name, l]));

  for (const name of FILL_LAYERS) {
    const layer = byName.get(name);
    if (!layer) continue;
    const scale = toPixel(layer.extent);
    for (const feature of layer.features) {
      if (feature.type !== 3) continue;
      const fill = fillFor(name, String(feature.properties.kind ?? ""), colors);
      if (!fill) continue;
      context.fillStyle = fill;
      context.beginPath();
      for (const ring of feature.rings) traceRing(context, ring, scale, shiftX, shiftY, true);
      context.fill("evenodd");
    }
  }

  for (const name of LINE_LAYERS) {
    const layer = byName.get(name);
    if (!layer) continue;
    const scale = toPixel(layer.extent);
    for (const feature of layer.features) {
      if (feature.type !== 2) continue;
      const line = lineFor(name, String(feature.properties.kind ?? ""), zoom, colors);
      if (!line) continue;
      context.strokeStyle = line.color;
      context.lineWidth = line.width;
      context.setLineDash(line.dash ?? []);
      context.beginPath();
      for (const ring of feature.rings) traceRing(context, ring, scale, shiftX, shiftY, false);
      context.stroke();
    }
  }

  return collectLabels(byName.get("places"), zoom, toPixel, shiftX, shiftY);
}

function traceRing(context: Context2D, ring: number[], scale: number, shiftX: number, shiftY: number, close: boolean) {
  if (ring.length < 4) return;
  context.moveTo(ring[0] * scale + shiftX, ring[1] * scale + shiftY);
  for (let i = 2; i < ring.length; i += 2) context.lineTo(ring[i] * scale + shiftX, ring[i + 1] * scale + shiftY);
  if (close) context.closePath();
}

function collectLabels(
  layer: Layer | undefined,
  zoom: number,
  toPixel: (extent: number) => number,
  shiftX: number,
  shiftY: number,
): LabelCandidate[] {
  if (!layer) return [];
  const scale = toPixel(layer.extent);
  const labels: LabelCandidate[] = [];

  for (const feature of layer.features) {
    if (feature.type !== 1) continue;
    const text = feature.properties["name:en"] ?? feature.properties.name;
    if (typeof text !== "string" || text.length === 0) continue;

    const style = labelFor(layer.name, String(feature.properties.kind ?? ""), feature.properties, zoom);
    const point = feature.rings[0];
    if (!style || !point) continue;

    const x = point[0] * scale + shiftX;
    const y = point[1] * scale + shiftY;
    if (x < 0 || y < 0 || x > TILE_SIZE || y > TILE_SIZE) continue;

    labels.push({ text: style.upper ? text.toUpperCase() : text, x, y, style });
  }
  return labels;
}
