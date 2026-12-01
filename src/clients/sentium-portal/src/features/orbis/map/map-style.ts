/**
 * The look of the offline map, for the Protomaps basemap schema (layers earth, landcover, landuse, water, roads,
 * transit, boundaries, buildings, places). Colours come from the portal's theme tokens, so the map follows the active
 * palette and light/dark mode.
 */

export interface MapColors {
  /** Where the archive has no tiles (outside a regional extract). */
  outside: string;
  water: string;
  land: string;
  green: string;
  urban: string;
  ice: string;
  building: string;
  road: string;
  majorRoad: string;
  highway: string;
  rail: string;
  boundary: string;
  label: string;
  labelHalo: string;
  marker: string;
}

const FALLBACK: MapColors = {
  outside: "#0a0806",
  water: "#1c2a3a",
  land: "#12100d",
  green: "#17221a",
  urban: "#181512",
  ice: "#20252b",
  building: "#221e19",
  road: "#3a342c",
  majorRoad: "#5a5044",
  highway: "#8a7550",
  rail: "#4a4440",
  boundary: "#8a8172",
  label: "#f0ebe3",
  labelHalo: "#0a0806",
  marker: "#e3b873",
};

const mix = (a: string, b: string, weight: number) => `color-mix(in srgb, ${a} ${Math.round(weight * 100)}%, ${b})`;

/**
 * Reads the theme tokens of an element (call again after a palette or theme change). Mixed colours are resolved to
 * plain rgb() through a probe element, since canvas fill styles do not take color-mix() everywhere.
 */
export function readMapColors(element: HTMLElement): MapColors {
  const style = getComputedStyle(element);
  const token = (name: string, fallback: string) => style.getPropertyValue(name).trim() || fallback;

  const probe = document.createElement("span");
  probe.style.display = "none";
  element.appendChild(probe);
  const resolve = (color: string) => {
    probe.style.color = "";
    probe.style.color = color;
    return getComputedStyle(probe).color || color;
  };

  const land = token("--bg-surface", FALLBACK.land);
  const text = token("--text-primary", FALLBACK.label);
  const muted = token("--text-dim", FALLBACK.boundary);
  const blue = token("--accent-blue", "#78a6f5");
  const green = token("--accent-green", "#62cf96");
  const accent = token("--accent", FALLBACK.marker);

  const colors: MapColors = {
    outside: token("--bg-base", FALLBACK.outside),
    water: mix(blue, land, 0.22),
    land,
    green: mix(green, land, 0.12),
    urban: mix(text, land, 0.04),
    ice: mix(text, land, 0.1),
    building: mix(text, land, 0.08),
    road: mix(text, land, 0.18),
    majorRoad: mix(text, land, 0.32),
    highway: mix(accent, land, 0.55),
    rail: mix(muted, land, 0.5),
    boundary: muted,
    label: text,
    labelHalo: token("--bg-base", FALLBACK.labelHalo),
    marker: accent,
  };

  const resolved = Object.fromEntries(Object.entries(colors).map(([key, value]) => [key, resolve(value)])) as unknown as MapColors;
  probe.remove();
  return resolved;
}

const GREEN_KINDS = new Set(["park", "forest", "wood", "nature_reserve", "national_park", "grassland", "scrub", "meadow", "golf_course", "cemetery", "farmland", "grass", "garden"]);
const ICE_KINDS = new Set(["glacier", "barren", "sand", "beach", "bare_rock"]);
const URBAN_KINDS = new Set(["urban_area", "residential", "industrial", "commercial", "retail", "military", "railway"]);

export function fillFor(layer: string, kind: string, colors: MapColors): string | null {
  switch (layer) {
    case "earth":
      return colors.land;
    case "water":
      return colors.water;
    case "buildings":
      return colors.building;
    case "landcover":
    case "landuse":
    case "natural":
      if (GREEN_KINDS.has(kind)) return colors.green;
      if (ICE_KINDS.has(kind)) return colors.ice;
      if (URBAN_KINDS.has(kind)) return colors.urban;
      return null;
    default:
      return null;
  }
}

export interface LineStyle {
  color: string;
  width: number;
  dash?: number[];
}

/** Widths are in tile pixels (a tile is drawn 512 px wide) and grow with the zoom. */
export function lineFor(layer: string, kind: string, zoom: number, colors: MapColors): LineStyle | null {
  const grow = (base: number, from: number) => base * Math.max(1, 1.35 ** (zoom - from));

  switch (layer) {
    case "water":
      return zoom >= 8 ? { color: colors.water, width: grow(0.8, 10) } : null;
    case "roads":
      if (kind === "highway") return { color: colors.highway, width: grow(1.4, 7) };
      if (kind === "major_road") return zoom >= 7 ? { color: colors.majorRoad, width: grow(1, 9) } : null;
      if (kind === "medium_road") return zoom >= 10 ? { color: colors.majorRoad, width: grow(0.8, 11) } : null;
      if (kind === "minor_road") return zoom >= 12 ? { color: colors.road, width: grow(0.6, 13) } : null;
      if (kind === "path") return zoom >= 14 ? { color: colors.road, width: 0.8, dash: [3, 3] } : null;
      // The basemap keeps railways in the roads layer (kind "rail"); runways and taxiways are left out.
      if (kind === "rail") return zoom >= 11 ? { color: colors.rail, width: 0.8, dash: [4, 3] } : null;
      if (kind === "aeroway") return null;
      return zoom >= 13 ? { color: colors.road, width: 0.5 } : null;
    case "transit":
      return zoom >= 11 && kind === "rail" ? { color: colors.rail, width: 0.8, dash: [4, 3] } : null;
    case "boundaries":
      if (kind === "country") return { color: colors.boundary, width: 1, dash: [5, 3] };
      return zoom >= 4 ? { color: colors.boundary, width: 0.6, dash: [2, 3] } : null;
    default:
      return null;
  }
}

export interface LabelStyle {
  size: number;
  weight: number;
  upper: boolean;
  /** Higher wins a collision. */
  priority: number;
}

/** Place labels: countries at low zoom, then regions, cities by population rank, then neighbourhoods. */
export function labelFor(layer: string, kind: string, properties: Record<string, unknown>, zoom: number): LabelStyle | null {
  if (layer !== "places") return null;

  const minZoom = typeof properties.min_zoom === "number" ? properties.min_zoom : 0;
  if (zoom + 0.5 < minZoom) return null;

  const rank = typeof properties.population_rank === "number" ? properties.population_rank : 0;
  switch (kind) {
    case "country":
      return zoom <= 7 ? { size: 13, weight: 600, upper: true, priority: 100 } : null;
    case "region":
      return zoom >= 4 && zoom <= 9 ? { size: 11, weight: 500, upper: true, priority: 60 } : null;
    case "locality":
      return { size: 10 + Math.min(6, rank / 2), weight: rank >= 10 ? 600 : 500, upper: false, priority: 40 + rank };
    case "neighbourhood":
    case "macrohood":
      return zoom >= 12 ? { size: 10, weight: 400, upper: false, priority: 10 } : null;
    default:
      return null;
  }
}
