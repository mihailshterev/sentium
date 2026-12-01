import { describe, expect, it } from "vitest";
import { project, unproject } from "./mercator";
import { decodeGeometry, decodeTile } from "./mvt";
import { findEntry, parseDirectory, zxyToTileId } from "./pmtiles";

/** Protobuf helpers for building test tiles by hand. */
const varint = (value: number): number[] => {
  const bytes: number[] = [];
  let v = value;
  while (v >= 0x80) {
    bytes.push((v % 0x80) | 0x80);
    v = Math.floor(v / 0x80);
  }
  bytes.push(v);
  return bytes;
};
const key = (field: number, wire: number) => varint(field * 8 + wire);
const bytesField = (field: number, payload: number[]) => [...key(field, 2), ...varint(payload.length), ...payload];
const stringField = (field: number, text: string) => bytesField(field, [...new TextEncoder().encode(text)]);
const zigzag = (n: number) => (n < 0 ? -2 * n - 1 : 2 * n);

describe("PMTiles", () => {
  it("numbers tiles by zoom level, then along the Hilbert curve", () => {
    expect(zxyToTileId(0, 0, 0)).toBe(0);
    expect([zxyToTileId(1, 0, 0), zxyToTileId(1, 0, 1), zxyToTileId(1, 1, 1), zxyToTileId(1, 1, 0)]).toEqual([1, 2, 3, 4]);
    expect(zxyToTileId(2, 0, 0)).toBe(5);
    expect(zxyToTileId(20, 0, 0)).toBe((4 ** 20 - 1) / 3);
    expect(() => zxyToTileId(1, 2, 0)).toThrow();
  });

  it("reads delta-encoded directories, with 0 offsets meaning 'right after the previous entry'", () => {
    // Three entries: ids 5, 6, 10; run lengths 1, 1, 0 (a leaf pointer); lengths 100, 50, 30; offsets 0, next, 400.
    const bytes = new Uint8Array([...varint(3), ...varint(5), ...varint(1), ...varint(4), 1, 1, 0, ...varint(100), ...varint(50), ...varint(30), ...varint(1), 0, ...varint(401)]);

    const entries = parseDirectory(bytes);

    expect(entries).toEqual([
      { tileId: 5, runLength: 1, length: 100, offset: 0 },
      { tileId: 6, runLength: 1, length: 50, offset: 100 },
      { tileId: 10, runLength: 0, length: 30, offset: 400 },
    ]);
  });

  it("finds a tile inside a run and follows leaf pointers", () => {
    const entries = [
      { tileId: 1, offset: 0, length: 10, runLength: 3 },
      { tileId: 8, offset: 10, length: 10, runLength: 1 },
      { tileId: 20, offset: 0, length: 99, runLength: 0 },
    ];

    expect(findEntry(entries, 3)?.tileId).toBe(1);
    expect(findEntry(entries, 4)).toBeNull();
    expect(findEntry(entries, 8)?.tileId).toBe(8);
    expect(findEntry(entries, 500)?.runLength).toBe(0);
    expect(findEntry(entries, 0)).toBeNull();
  });
});

describe("vector tiles", () => {
  it("decodes move/line/close commands into absolute rings", () => {
    // MoveTo(1) to (2,3); LineTo(3) by (+1,0) (0,+1) (-1,0); ClosePath.
    const commands = [(1 & 7) | (1 << 3), zigzag(2), zigzag(3), (2 & 7) | (3 << 3), zigzag(1), 0, 0, zigzag(1), zigzag(-1), 0, 7 | (1 << 3)];

    expect(decodeGeometry(commands)).toEqual([[2, 3, 3, 3, 3, 4, 2, 4, 2, 3]]);
  });

  it("decodes layers, features and their properties", () => {
    const geometry = [9, zigzag(100), zigzag(200)];
    const feature = [...bytesField(2, [0, 0, 1, 1]), ...key(3, 0), 1, ...bytesField(4, geometry.flatMap(varint))];
    const layer = [
      ...stringField(1, "places"),
      ...bytesField(2, feature),
      ...stringField(3, "name"),
      ...stringField(3, "population_rank"),
      ...bytesField(4, stringField(1, "Sofia")),
      ...bytesField(4, [...key(4, 0), 12]),
      ...key(5, 0),
      ...varint(4096),
    ];
    const tile = new Uint8Array(bytesField(3, layer));

    const [places] = decodeTile(tile.buffer);

    expect(places.name).toBe("places");
    expect(places.extent).toBe(4096);
    expect(places.features[0].type).toBe(1);
    expect(places.features[0].rings).toEqual([[100, 200]]);
    expect(places.features[0].properties).toEqual({ name: "Sofia", population_rank: 12 });
  });
});

describe("mercator", () => {
  it("projects into 256 world pixels and back", () => {
    expect(project(0, 0)).toEqual([128, 128]);
    const [x, y] = project(23.3242, 42.6975);
    const [lon, lat] = unproject(x, y);
    expect(lon).toBeCloseTo(23.3242, 6);
    expect(lat).toBeCloseTo(42.6975, 6);
  });
});
