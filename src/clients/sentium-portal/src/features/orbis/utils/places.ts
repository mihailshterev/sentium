import type { Place } from "@/features/orbis/types/orbis";

/** "City · София", "Neighbourhood", "Library article". */
export function describePlace(place: Place): string {
  if (place.kind === "article") return "Library article";
  const kind = place.kind === "locality" ? (place.kindDetail ?? "place") : place.kind === "macrohood" ? "district" : place.kind;
  const label = kind.replaceAll("_", " ");
  const capitalized = label.charAt(0).toUpperCase() + label.slice(1);
  return place.localName ? `${capitalized} · ${place.localName}` : capitalized;
}
