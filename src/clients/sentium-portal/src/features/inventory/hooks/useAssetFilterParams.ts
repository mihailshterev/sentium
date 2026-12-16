import { useCallback, useMemo } from "react";
import { useSearchParams } from "react-router";
import type { AssetFilters, AssetSort } from "../types/inventory";

/** Reads the asset filters from the page URL (`?q=&location=&nested=&category=&tag=&shared=&sort=`). */
export function parseFilterParams(params: URLSearchParams): AssetFilters {
  const shared = params.get("shared");
  return {
    q: params.get("q") ?? "",
    locationId: params.get("location"),
    includeSubLocations: params.get("nested") !== "false",
    category: params.get("category"),
    tags: params.getAll("tag"),
    agentAccessible: shared === null ? null : shared === "true",
    sort: (params.get("sort") as AssetSort | null) ?? "Name",
  };
}

/** Writes `changes` into `params` in the page-URL form {@link parseFilterParams} reads. */
export function applyFilterParams(params: URLSearchParams, changes: Partial<AssetFilters>): URLSearchParams {
  const next = new URLSearchParams(params);
  const set = (key: string, value: string | null | undefined) => (value ? next.set(key, value) : next.delete(key));

  if ("q" in changes) set("q", changes.q?.trim());
  if ("locationId" in changes) set("location", changes.locationId);
  if ("includeSubLocations" in changes) set("nested", changes.includeSubLocations === false ? "false" : null);
  if ("category" in changes) set("category", changes.category);
  if ("agentAccessible" in changes) set("shared", changes.agentAccessible == null ? null : String(changes.agentAccessible));
  if ("sort" in changes) set("sort", changes.sort === "Name" ? null : changes.sort);
  if ("tags" in changes) {
    next.delete("tag");
    for (const tag of changes.tags ?? []) next.append("tag", tag);
  }
  return next;
}

/** The asset filters kept in the page URL, so a filtered view can be bookmarked, shared and printed. */
export function useAssetFilterParams(): [AssetFilters, (changes: Partial<AssetFilters>) => void] {
  const [params, setParams] = useSearchParams();

  const filters = useMemo(() => parseFilterParams(params), [params]);

  const update = useCallback(
    (changes: Partial<AssetFilters>) => setParams((prev) => applyFilterParams(prev, changes), { replace: true }),
    [setParams],
  );

  return [filters, update];
}
