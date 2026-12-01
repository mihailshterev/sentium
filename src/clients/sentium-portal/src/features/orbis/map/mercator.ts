/** Web Mercator in "world pixels": the whole world is 256×256 at zoom 0 and doubles with each zoom level. */
export const WORLD_SIZE = 256;
const MAX_LATITUDE = 85.0511287798;

export function project(longitude: number, latitude: number): [number, number] {
  const lat = Math.max(-MAX_LATITUDE, Math.min(MAX_LATITUDE, latitude));
  const sin = Math.sin((lat * Math.PI) / 180);
  return [((longitude + 180) / 360) * WORLD_SIZE, (0.5 - Math.log((1 + sin) / (1 - sin)) / (4 * Math.PI)) * WORLD_SIZE];
}

export function unproject(x: number, y: number): [number, number] {
  const longitude = (x / WORLD_SIZE) * 360 - 180;
  const n = Math.PI - (2 * Math.PI * y) / WORLD_SIZE;
  return [longitude, (180 / Math.PI) * Math.atan(Math.sinh(n))];
}
