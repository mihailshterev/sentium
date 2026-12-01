import { attachPanZoom, type PanZoomHandle } from "@/shared/utils/pan-zoom";
import { observeThemeChanges } from "@/shared/ui/state/theme-store";
import { project, unproject, WORLD_SIZE } from "./mercator";
import { readMapColors, type MapColors } from "./map-style";
import { TILE_SIZE, type LabelCandidate } from "./tile-painter";
import { createTileProvider, type TileProvider } from "./tile-provider";

export interface MapMarker {
  id: string;
  latitude: number;
  longitude: number;
  title: string;
}

export interface MapViewState {
  longitude: number;
  latitude: number;
  zoom: number;
  /** West, south, east, north in degrees. */
  bounds: [number, number, number, number];
}

export interface MapEngineOptions {
  /** The PMTiles archive in the library's maps folder, read by HTTP range. */
  fileName: string;
  tileType: number;
  minZoom: number;
  maxZoom: number;
  /** Called once the view has stopped moving, not on every frame of a pan. */
  onViewIdle?: (view: MapViewState) => void;
  onMarkerClick?: (marker: MapMarker) => void;
}

interface LabelSprite {
  image: HTMLCanvasElement;
  /** CSS pixels, halo included. */
  width: number;
  height: number;
  textWidth: number;
}

interface TileEntry {
  state: "loading" | "ready" | "empty";
  requestId: number;
  image?: ImageBitmap;
  labels: LabelCandidate[];
  used: number;
}

/** How far past the archive's deepest zoom the map still zooms, by painting the deepest tiles larger. */
const OVERZOOM = 4;
/** Painted tiles kept for panning back; each is TILE_SIZE² × pixelRatio² × 4 bytes (1–4 MB). */
const MAX_CACHED_TILES = 160;
const MAX_FALLBACK_DEPTH = 4;
const VIEW_IDLE_MS = 200;
const MARKER_RADIUS = 5;
const MARKER_HIT = 9;
const LABEL_PADDING = 6;
const LABEL_HALO = 3;
const MAX_LABEL_SPRITES = 600;

/**
 * The offline map on a 2D canvas: pan and zoom (the portal's own pan-zoom), tiles painted by workers off the main
 * thread and drawn as bitmaps, labels placed across tiles without overlaps, and clickable article markers. Draws only
 * when something changed; tiles panned away before they arrive are cancelled.
 */
export class MapEngine {
  private readonly canvas: HTMLCanvasElement;
  private readonly options: MapEngineOptions;
  private readonly context: CanvasRenderingContext2D;
  private readonly panZoom: PanZoomHandle;
  private readonly resizeObserver: ResizeObserver;
  private readonly stopThemeWatch: () => void;
  private readonly provider: TileProvider;
  private readonly tiles = new Map<string, TileEntry>();
  private readonly labelSprites = new Map<string, LabelSprite>();
  private colors: MapColors;
  private markers: MapMarker[] = [];
  private markerHits: { marker: MapMarker; x: number; y: number }[] = [];
  private width = 0;
  private height = 0;
  private pixelRatio = 1;
  private frame = 0;
  private idleTimer = 0;
  private clock = 0;

  constructor(canvas: HTMLCanvasElement, options: MapEngineOptions) {
    this.canvas = canvas;
    this.options = options;
    const context = canvas.getContext("2d");
    if (!context) throw new Error("Canvas 2D is not available.");
    this.context = context;
    this.colors = readMapColors(canvas.parentElement ?? canvas);
    this.pixelRatio = Math.min(2, window.devicePixelRatio || 1);
    this.provider = createTileProvider({
      fileName: options.fileName,
      tileType: options.tileType,
      maxZoom: options.maxZoom,
      pixelRatio: this.pixelRatio,
      colors: this.colors,
    });

    this.panZoom = attachPanZoom(canvas, {
      minScale: 2 ** Math.max(0, options.minZoom),
      maxScale: 2 ** (options.maxZoom + OVERZOOM),
      onChange: () => this.requestRender(),
    });

    this.resizeObserver = new ResizeObserver(() => this.resize());
    this.resizeObserver.observe(canvas);
    canvas.addEventListener("click", this.onClick);
    this.stopThemeWatch = observeThemeChanges(() => {
      this.colors = readMapColors(canvas.parentElement ?? canvas);
      this.provider.setColors(this.colors);
      this.labelSprites.clear();
      this.clearTiles();
      this.requestRender();
    });
    this.resize();
  }

  get zoom(): number {
    return Math.log2(this.panZoom.transform.k);
  }

  setView(longitude: number, latitude: number, zoom: number) {
    const k = 2 ** Math.min(this.options.maxZoom + OVERZOOM, Math.max(this.options.minZoom, zoom));
    const [wx, wy] = project(longitude, latitude);
    this.panZoom.setTransform({ k, x: this.width / 2 - wx * k, y: this.height / 2 - wy * k });
  }

  setMarkers(markers: MapMarker[]) {
    this.markers = markers;
    this.requestRender();
  }

  destroy() {
    cancelAnimationFrame(this.frame);
    window.clearTimeout(this.idleTimer);
    this.clearTiles();
    this.labelSprites.clear();
    this.provider.destroy();
    this.panZoom.detach();
    this.resizeObserver.disconnect();
    this.stopThemeWatch();
    this.canvas.removeEventListener("click", this.onClick);
  }

  private readonly onClick = (event: MouseEvent) => {
    if (this.panZoom.dragged || !this.options.onMarkerClick) return;
    const rect = this.canvas.getBoundingClientRect();
    const x = event.clientX - rect.left;
    const y = event.clientY - rect.top;
    const hit = this.markerHits.find((m) => (m.x - x) ** 2 + (m.y - y) ** 2 <= MARKER_HIT ** 2);
    if (hit) this.options.onMarkerClick(hit.marker);
  };

  private resize() {
    const rect = this.canvas.getBoundingClientRect();
    const center = this.width > 0 ? this.panZoom.toWorld(this.width / 2, this.height / 2) : null;
    this.width = Math.max(1, rect.width);
    this.height = Math.max(1, rect.height);
    this.canvas.width = Math.round(this.width * this.pixelRatio);
    this.canvas.height = Math.round(this.height * this.pixelRatio);

    if (center) {
      const { k } = this.panZoom.transform;
      this.panZoom.setTransform({ k, x: this.width / 2 - center[0] * k, y: this.height / 2 - center[1] * k });
    } else {
      this.requestRender();
    }
  }

  private requestRender() {
    if (this.frame) return;
    this.frame = requestAnimationFrame(() => {
      this.frame = 0;
      this.render();
    });
  }

  private render() {
    const { context, width, height } = this;
    const { k, x: tx, y: ty } = this.panZoom.transform;
    this.clock++;

    context.setTransform(this.pixelRatio, 0, 0, this.pixelRatio, 0, 0);
    context.fillStyle = this.colors.outside;
    context.fillRect(0, 0, width, height);

    const z = Math.max(0, Math.min(this.options.maxZoom + OVERZOOM, Math.round(Math.log2(k))));
    const count = 2 ** z;
    const tileWorld = WORLD_SIZE / count;
    const tileScreen = tileWorld * k;

    const [left, top] = this.panZoom.toWorld(0, 0);
    const [right, bottom] = this.panZoom.toWorld(width, height);
    const x0 = Math.max(0, Math.floor(left / tileWorld));
    const y0 = Math.max(0, Math.floor(top / tileWorld));
    const x1 = Math.min(count - 1, Math.floor(right / tileWorld));
    const y1 = Math.min(count - 1, Math.floor(bottom / tileWorld));

    const labels: { candidate: LabelCandidate; x: number; y: number }[] = [];
    context.imageSmoothingEnabled = true;

    for (let row = y0; row <= y1; row++) {
      for (let column = x0; column <= x1; column++) {
        const sx = column * tileWorld * k + tx;
        const sy = row * tileWorld * k + ty;
        const tile = this.tile(z, column, row);

        if (tile.state === "ready" && tile.image) {
          context.drawImage(tile.image, sx, sy, tileScreen, tileScreen);
          const scale = tileScreen / TILE_SIZE;
          for (const candidate of tile.labels) labels.push({ candidate, x: sx + candidate.x * scale, y: sy + candidate.y * scale });
        } else if (tile.state === "loading" && !this.drawChildren(z, column, row, sx, sy, tileScreen)) {
          this.drawAncestor(z, column, row, sx, sy, tileScreen);
        }
      }
    }

    this.drawLabels(labels);
    this.drawMarkers(k, tx, ty);
    this.cancelUnseen();
    this.evict();
    this.scheduleIdle(left, top, right, bottom);
  }

  /** Zooming out: the tiles of the next zoom in are already painted, so they stand in until the parent arrives. */
  private drawChildren(z: number, x: number, y: number, sx: number, sy: number, size: number): boolean {
    const half = size / 2;
    let drew = false;
    for (let dy = 0; dy < 2; dy++) {
      for (let dx = 0; dx < 2; dx++) {
        const child = this.tiles.get(`${z + 1}/${x * 2 + dx}/${y * 2 + dy}`);
        if (child?.state !== "ready" || !child.image) continue;
        this.context.drawImage(child.image, sx + dx * half, sy + dy * half, half, half);
        child.used = this.clock;
        drew = true;
      }
    }
    return drew;
  }

  /** Zooming in or panning: the nearest painted ancestor is drawn stretched, so the map never shows holes. */
  private drawAncestor(z: number, x: number, y: number, sx: number, sy: number, size: number) {
    for (let depth = 1; depth <= MAX_FALLBACK_DEPTH && z - depth >= 0; depth++) {
      const parent = this.tiles.get(`${z - depth}/${x >> depth}/${y >> depth}`);
      if (parent?.state !== "ready" || !parent.image) continue;

      const part = parent.image.width / 2 ** depth;
      const offsetX = (x - ((x >> depth) << depth)) * part;
      const offsetY = (y - ((y >> depth) << depth)) * part;
      this.context.drawImage(parent.image, offsetX, offsetY, part, part, sx, sy, size, size);
      parent.used = this.clock;
      return;
    }
  }

  private drawLabels(labels: { candidate: LabelCandidate; x: number; y: number }[]) {
    const placed: [number, number, number, number][] = [];
    labels.sort((a, b) => b.candidate.style.priority - a.candidate.style.priority);

    for (const { candidate, x, y } of labels) {
      const { size } = candidate.style;
      const sprite = this.labelSprite(candidate);
      const w = sprite.textWidth + LABEL_PADDING;
      const box: [number, number, number, number] = [x - w / 2, y - size / 2 - 2, x + w / 2, y + size / 2 + 2];
      if (box[2] < 0 || box[0] > this.width || box[3] < 0 || box[1] > this.height) continue;
      if (placed.some((p) => box[0] < p[2] && box[2] > p[0] && box[1] < p[3] && box[3] > p[1])) continue;

      placed.push(box);
      this.context.drawImage(sprite.image, x - sprite.width / 2, y - sprite.height / 2, sprite.width, sprite.height);
    }
  }

  /**
   * A label with its halo, drawn once into a small canvas and then copied each frame: outlined text is one of the
   * slowest things a canvas draws, and the same labels stay on screen frame after frame.
   */
  private labelSprite(candidate: LabelCandidate): LabelSprite {
    const { size, weight } = candidate.style;
    const font = `${weight} ${size}px system-ui, sans-serif`;
    const key = `${font}|${candidate.text}`;
    const cached = this.labelSprites.get(key);
    if (cached) {
      // Re-inserting keeps the map in least-recently-used order.
      this.labelSprites.delete(key);
      this.labelSprites.set(key, cached);
      return cached;
    }

    const image = document.createElement("canvas");
    const context = image.getContext("2d")!;
    context.font = font;
    const textWidth = context.measureText(candidate.text).width;
    const width = Math.ceil(textWidth + 2 * LABEL_HALO + 2);
    const height = Math.ceil(size * 1.4 + 2 * LABEL_HALO);
    image.width = Math.ceil(width * this.pixelRatio);
    image.height = Math.ceil(height * this.pixelRatio);

    // Resizing a canvas resets its drawing state, so the font is set again.
    context.scale(this.pixelRatio, this.pixelRatio);
    context.font = font;
    context.textAlign = "center";
    context.textBaseline = "middle";
    context.lineJoin = "round";
    context.lineWidth = LABEL_HALO;
    context.strokeStyle = this.colors.labelHalo;
    context.fillStyle = this.colors.label;
    context.strokeText(candidate.text, width / 2, height / 2);
    context.fillText(candidate.text, width / 2, height / 2);

    const sprite = { image, width, height, textWidth };
    this.labelSprites.set(key, sprite);
    if (this.labelSprites.size > MAX_LABEL_SPRITES) this.labelSprites.delete(this.labelSprites.keys().next().value!);
    return sprite;
  }

  private drawMarkers(k: number, tx: number, ty: number) {
    const { context } = this;
    this.markerHits = [];
    context.fillStyle = this.colors.marker;
    context.strokeStyle = this.colors.labelHalo;
    context.lineWidth = 1.5;

    for (const marker of this.markers) {
      const [wx, wy] = project(marker.longitude, marker.latitude);
      const x = wx * k + tx;
      const y = wy * k + ty;
      if (x < -MARKER_HIT || y < -MARKER_HIT || x > this.width + MARKER_HIT || y > this.height + MARKER_HIT) continue;

      context.beginPath();
      context.arc(x, y, MARKER_RADIUS, 0, Math.PI * 2);
      context.fill();
      context.stroke();
      this.markerHits.push({ marker, x, y });
    }
  }

  private scheduleIdle(left: number, top: number, right: number, bottom: number) {
    if (!this.options.onViewIdle) return;
    window.clearTimeout(this.idleTimer);
    const view = this.view(left, top, right, bottom);
    this.idleTimer = window.setTimeout(() => this.options.onViewIdle?.(view), VIEW_IDLE_MS);
  }

  private view(left: number, top: number, right: number, bottom: number): MapViewState {
    const [longitude, latitude] = unproject((left + right) / 2, (top + bottom) / 2);
    const [west, north] = unproject(Math.max(0, left), Math.max(0, top));
    const [east, south] = unproject(Math.min(WORLD_SIZE, right), Math.min(WORLD_SIZE, bottom));
    return { longitude, latitude, zoom: this.zoom, bounds: [west, south, east, north] };
  }

  private tile(z: number, x: number, y: number): TileEntry {
    const key = `${z}/${x}/${y}`;
    let entry = this.tiles.get(key);
    if (!entry) {
      const created: TileEntry = { state: "loading", requestId: 0, labels: [], used: this.clock };
      created.requestId = this.provider.request(z, x, y, (tile) => {
        if (this.tiles.get(key) !== created) {
          tile?.image.close();
          return;
        }
        created.image = tile?.image;
        created.labels = tile?.labels ?? [];
        created.state = tile ? "ready" : "empty";
        this.requestRender();
      });
      this.tiles.set(key, created);
      entry = created;
    }
    entry.used = this.clock;
    return entry;
  }

  /** A tile still loading that was not on screen this frame is no longer wanted: its worker skips the painting. */
  private cancelUnseen() {
    for (const [key, entry] of this.tiles) {
      if (entry.state === "loading" && entry.used < this.clock) {
        this.provider.cancel(entry.requestId);
        this.tiles.delete(key);
      }
    }
  }

  private evict() {
    if (this.tiles.size <= MAX_CACHED_TILES) return;
    const oldest = [...this.tiles.entries()].filter(([, entry]) => entry.used < this.clock).sort((a, b) => a[1].used - b[1].used);
    for (const [key, entry] of oldest.slice(0, this.tiles.size - MAX_CACHED_TILES)) {
      entry.image?.close();
      this.tiles.delete(key);
    }
  }

  private clearTiles() {
    for (const entry of this.tiles.values()) {
      if (entry.state === "loading") this.provider.cancel(entry.requestId);
      entry.image?.close();
    }
    this.tiles.clear();
  }
}
