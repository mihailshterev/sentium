/**
 * A minimal PMTiles v3 reader (https://github.com/protomaps/PMTiles/blob/main/spec/v3/spec.md): the header and the
 * root directory come with the first request, leaf directories and tiles are fetched by HTTP range as needed. Gzip is
 * undone with the browser's own DecompressionStream, so no library is needed.
 */

export const Compression = { Unknown: 0, None: 1, Gzip: 2, Brotli: 3, Zstd: 4 } as const;
export type Compression = (typeof Compression)[keyof typeof Compression];

export const TileType = { Unknown: 0, Mvt: 1, Png: 2, Jpeg: 3, Webp: 4, Avif: 5 } as const;
export type TileType = (typeof TileType)[keyof typeof TileType];

export interface PmTilesHeader {
  rootDirectoryOffset: number;
  rootDirectoryLength: number;
  leafDirectoryOffset: number;
  tileDataOffset: number;
  internalCompression: Compression;
  tileCompression: Compression;
  tileType: TileType;
  minZoom: number;
  maxZoom: number;
}

export interface DirectoryEntry {
  tileId: number;
  offset: number;
  length: number;
  /** 0 marks a pointer to a leaf directory rather than tile data. */
  runLength: number;
}

const HEADER_SIZE = 127;
/** The root directory must fit in the first 16 KiB by the spec, so one request covers both. */
const INITIAL_FETCH = 16_384;
const MAX_ZOOM = 26;
const MAX_LEAF_DEPTH = 3;

/** tzValues[z]: the number of tiles on all zoom levels below z (tile ids start counting at zoom 0). */
const TILES_BELOW = Array.from({ length: MAX_ZOOM + 1 }, (_, z) => {
  let total = 0;
  for (let a = 0; a < z; a++) total += 4 ** a;
  return total;
});

/** The tile id of z/x/y: tiles of lower zooms first, then the position along the Hilbert curve of zoom z. */
export function zxyToTileId(z: number, x: number, y: number): number {
  if (z > MAX_ZOOM) throw new Error(`Zoom ${z} is beyond the PMTiles maximum of ${MAX_ZOOM}.`);
  const n = 2 ** z;
  if (x < 0 || y < 0 || x >= n || y >= n) throw new Error(`Tile ${z}/${x}/${y} is outside its zoom level.`);

  let tx = x;
  let ty = y;
  let d = 0;
  for (let s = n / 2; s >= 1; s /= 2) {
    const rx = (tx & s) > 0 ? 1 : 0;
    const ry = (ty & s) > 0 ? 1 : 0;
    d += s * s * ((3 * rx) ^ ry);
    if (ry === 0) {
      if (rx === 1) {
        tx = s - 1 - tx;
        ty = s - 1 - ty;
      }
      [tx, ty] = [ty, tx];
    }
  }
  return TILES_BELOW[z] + d;
}

export function parseHeader(view: DataView): PmTilesHeader {
  const magic = String.fromCharCode(...new Uint8Array(view.buffer, view.byteOffset, 7));
  if (magic !== "PMTiles" || view.getUint8(7) !== 3) throw new Error("Not a PMTiles v3 archive.");

  const u64 = (offset: number) => Number(view.getBigUint64(offset, true));
  return {
    rootDirectoryOffset: u64(8),
    rootDirectoryLength: u64(16),
    leafDirectoryOffset: u64(40),
    tileDataOffset: u64(56),
    internalCompression: view.getUint8(97) as Compression,
    tileCompression: view.getUint8(98) as Compression,
    tileType: view.getUint8(99) as TileType,
    minZoom: view.getUint8(100),
    maxZoom: view.getUint8(101),
  };
}

/** Reads a varint-encoded directory (after decompression). */
export function parseDirectory(bytes: Uint8Array): DirectoryEntry[] {
  let position = 0;
  const varint = () => {
    let value = 0;
    let shift = 1;
    for (;;) {
      const byte = bytes[position++];
      if (byte === undefined) throw new Error("Truncated PMTiles directory.");
      value += (byte & 0x7f) * shift;
      if (byte < 0x80) return value;
      shift *= 128;
    }
  };

  const count = varint();
  const entries: DirectoryEntry[] = Array.from({ length: count }, () => ({ tileId: 0, offset: 0, length: 0, runLength: 0 }));

  let lastId = 0;
  for (const entry of entries) {
    lastId += varint();
    entry.tileId = lastId;
  }
  for (const entry of entries) entry.runLength = varint();
  for (const entry of entries) entry.length = varint();
  for (let i = 0; i < count; i++) {
    const value = varint();
    // 0 means "right after the previous entry", anything else is offset + 1.
    entries[i].offset = value === 0 && i > 0 ? entries[i - 1].offset + entries[i - 1].length : value - 1;
  }
  return entries;
}

/** The entry covering tileId: the last one starting at or before it (binary search). */
export function findEntry(entries: DirectoryEntry[], tileId: number): DirectoryEntry | null {
  let low = 0;
  let high = entries.length - 1;
  while (low <= high) {
    const middle = (low + high) >> 1;
    const delta = tileId - entries[middle].tileId;
    if (delta > 0) low = middle + 1;
    else if (delta < 0) high = middle - 1;
    else return entries[middle];
  }

  // No exact match: a run that started earlier may still cover it, and a leaf pointer covers everything after it.
  if (high >= 0) {
    const entry = entries[high];
    if (entry.runLength === 0 || tileId - entry.tileId < entry.runLength) return entry;
  }
  return null;
}

export async function decompress(bytes: ArrayBuffer, compression: Compression): Promise<ArrayBuffer> {
  if (compression === Compression.None || compression === Compression.Unknown) return bytes;
  if (compression !== Compression.Gzip) throw new Error("Only gzip-compressed PMTiles archives are supported.");
  const body = new Response(bytes).body;
  if (!body) return bytes;
  return new Response(body.pipeThrough(new DecompressionStream("gzip"))).arrayBuffer();
}

/** Where Sentium serves the library's map files. */
const MAPS_PATH = "/api/orbis/maps/";

/**
 * One map archive of the library, read over HTTP ranges, with its header and directories cached. It is named by file
 * name, not URL, so it can only ever read Sentium's own map files, whatever a (worker) message hands it.
 */
export class PmTilesSource {
  private readonly url: string;
  private header: Promise<{ header: PmTilesHeader; root: DirectoryEntry[] }> | null = null;
  private readonly leaves = new Map<number, Promise<DirectoryEntry[]>>();

  constructor(fileName: string) {
    this.url = MAPS_PATH + encodeURIComponent(fileName);
  }

  /** The (decompressed) bytes of one tile, or null where the archive has none. */
  async getTile(z: number, x: number, y: number, signal?: AbortSignal): Promise<ArrayBuffer | null> {
    const { header, root } = await this.load();
    const tileId = zxyToTileId(z, x, y);

    let entries = root;
    for (let depth = 0; depth <= MAX_LEAF_DEPTH; depth++) {
      const entry = findEntry(entries, tileId);
      if (!entry) return null;

      if (entry.runLength > 0) {
        const bytes = await this.range(header.tileDataOffset + entry.offset, entry.length, signal);
        return decompress(bytes, header.tileCompression);
      }

      entries = await this.leaf(header, entry.offset, entry.length);
    }
    return null;
  }

  private load() {
    this.header ??= (async () => {
      const first = await this.range(0, INITIAL_FETCH);
      const header = parseHeader(new DataView(first, 0, HEADER_SIZE));
      const rootBytes =
        header.rootDirectoryOffset + header.rootDirectoryLength <= first.byteLength
          ? first.slice(header.rootDirectoryOffset, header.rootDirectoryOffset + header.rootDirectoryLength)
          : await this.range(header.rootDirectoryOffset, header.rootDirectoryLength);
      const root = parseDirectory(new Uint8Array(await decompress(rootBytes, header.internalCompression)));
      return { header, root };
    })();
    return this.header;
  }

  private leaf(header: PmTilesHeader, offset: number, length: number): Promise<DirectoryEntry[]> {
    let leaf = this.leaves.get(offset);
    if (!leaf) {
      leaf = this.range(header.leafDirectoryOffset + offset, length)
        .then((bytes) => decompress(bytes, header.internalCompression))
        .then((bytes) => parseDirectory(new Uint8Array(bytes)));
      this.leaves.set(offset, leaf);
    }
    return leaf;
  }

  private async range(offset: number, length: number, signal?: AbortSignal): Promise<ArrayBuffer> {
    const response = await fetch(this.url, { headers: { Range: `bytes=${offset}-${offset + length - 1}` }, signal, credentials: "same-origin" });
    if (!response.ok) throw new Error(`Map tiles could not be read (HTTP ${response.status}).`);
    const bytes = await response.arrayBuffer();
    // A server that ignores Range sends the whole file.
    return response.status === 200 && bytes.byteLength > length ? bytes.slice(offset, offset + length) : bytes;
  }
}
