/**
 * Decodes Mapbox Vector Tiles (spec v2) with a small protobuf reader: layers, features, their properties and
 * geometries in tile coordinates (0..extent). Only what drawing needs; no library.
 */

export type GeometryType = 1 | 2 | 3;
export type PropertyValue = string | number | boolean;

export interface Feature {
  type: GeometryType;
  /** Points: one ring per point group; lines: one ring per line; polygons: outer and inner rings. */
  rings: number[][];
  properties: Record<string, PropertyValue>;
}

export interface Layer {
  name: string;
  extent: number;
  features: Feature[];
}

const WIRE_VARINT = 0;
const WIRE_64BIT = 1;
const WIRE_BYTES = 2;
const WIRE_32BIT = 5;

class ProtobufReader {
  position: number;
  readonly end: number;
  private readonly bytes: Uint8Array;
  private readonly view: DataView;

  constructor(bytes: Uint8Array, start = 0, end = bytes.length) {
    this.bytes = bytes;
    this.position = start;
    this.end = end;
    this.view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  }

  get done() {
    return this.position >= this.end;
  }

  varint(): number {
    let value = 0;
    let shift = 1;
    for (;;) {
      if (this.position >= this.end) throw new Error("Truncated vector tile.");
      const byte = this.bytes[this.position++];
      value += (byte & 0x7f) * shift;
      if (byte < 0x80) return value;
      shift *= 128;
    }
  }

  zigzag(): number {
    const value = this.varint();
    return value % 2 === 1 ? -(value + 1) / 2 : value / 2;
  }

  tag(): { field: number; wire: number } {
    const key = this.varint();
    return { field: Math.floor(key / 8), wire: key & 7 };
  }

  bytesField(): ProtobufReader {
    const length = this.varint();
    const start = this.position;
    this.position += length;
    return new ProtobufReader(this.bytes, start, start + length);
  }

  string(): string {
    const field = this.bytesField();
    return new TextDecoder().decode(this.bytes.subarray(field.position, field.end));
  }

  float(): number {
    const value = this.view.getFloat32(this.position, true);
    this.position += 4;
    return value;
  }

  double(): number {
    const value = this.view.getFloat64(this.position, true);
    this.position += 8;
    return value;
  }

  packed(): number[] {
    const field = this.bytesField();
    const values: number[] = [];
    while (!field.done) values.push(field.varint());
    return values;
  }

  skip(wire: number) {
    if (wire === WIRE_VARINT) this.varint();
    else if (wire === WIRE_64BIT) this.position += 8;
    else if (wire === WIRE_BYTES) this.position += this.varint();
    else if (wire === WIRE_32BIT) this.position += 4;
    else throw new Error(`Unsupported protobuf wire type ${wire}.`);
  }
}

export function decodeTile(buffer: ArrayBuffer): Layer[] {
  const reader = new ProtobufReader(new Uint8Array(buffer));
  const layers: Layer[] = [];
  while (!reader.done) {
    const { field, wire } = reader.tag();
    if (field === 3 && wire === WIRE_BYTES) layers.push(decodeLayer(reader.bytesField()));
    else reader.skip(wire);
  }
  return layers;
}

function decodeLayer(reader: ProtobufReader): Layer {
  let name = "";
  let extent = 4096;
  const keys: string[] = [];
  const values: PropertyValue[] = [];
  const rawFeatures: ProtobufReader[] = [];

  while (!reader.done) {
    const { field, wire } = reader.tag();
    if (field === 1) name = reader.string();
    else if (field === 2) rawFeatures.push(reader.bytesField());
    else if (field === 3) keys.push(reader.string());
    else if (field === 4) values.push(decodeValue(reader.bytesField()));
    else if (field === 5) extent = reader.varint();
    else reader.skip(wire);
  }

  return { name, extent, features: rawFeatures.map((f) => decodeFeature(f, keys, values)) };
}

function decodeValue(reader: ProtobufReader): PropertyValue {
  let value: PropertyValue = "";
  while (!reader.done) {
    const { field, wire } = reader.tag();
    if (field === 1) value = reader.string();
    else if (field === 2) value = reader.float();
    else if (field === 3) value = reader.double();
    else if (field === 4 || field === 5) value = reader.varint();
    else if (field === 6) value = reader.zigzag();
    else if (field === 7) value = reader.varint() !== 0;
    else reader.skip(wire);
  }
  return value;
}

function decodeFeature(reader: ProtobufReader, keys: string[], values: PropertyValue[]): Feature {
  let type: GeometryType = 1;
  let tags: number[] = [];
  let geometry: number[] = [];

  while (!reader.done) {
    const { field, wire } = reader.tag();
    if (field === 2) tags = reader.packed();
    else if (field === 3) type = reader.varint() as GeometryType;
    else if (field === 4) geometry = reader.packed();
    else reader.skip(wire);
  }

  const properties: Record<string, PropertyValue> = {};
  for (let i = 0; i + 1 < tags.length; i += 2) {
    const key = keys[tags[i]];
    if (key !== undefined && values[tags[i + 1]] !== undefined) properties[key] = values[tags[i + 1]];
  }

  return { type, rings: decodeGeometry(geometry), properties };
}

const zigzag = (n: number) => (n % 2 === 1 ? -(n + 1) / 2 : n / 2);

/** Command integers: id 1 MoveTo, 2 LineTo, 7 ClosePath; the count sits in the upper bits; coordinates are deltas. */
export function decodeGeometry(commands: number[]): number[][] {
  const rings: number[][] = [];
  let ring: number[] | null = null;
  let x = 0;
  let y = 0;

  for (let i = 0; i < commands.length; ) {
    const command = commands[i] & 7;
    const count = commands[i] >> 3;
    i++;

    if (command === 7) {
      if (ring && ring.length >= 2) ring.push(ring[0], ring[1]);
      continue;
    }

    for (let n = 0; n < count && i + 1 < commands.length; n++) {
      x += zigzag(commands[i++]);
      y += zigzag(commands[i++]);
      if (command === 1) {
        ring = [];
        rings.push(ring);
      }
      ring?.push(x, y);
    }
  }
  return rings;
}
