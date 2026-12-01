import { useEffect, useMemo, useRef, useState } from "react";
import { useNavigate, useSearchParams } from "react-router";
import { useQuery } from "@tanstack/react-query";
import { MapIcon } from "lucide-react";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";
import { EmptyState } from "@/shared/ui/empty-state";
import { SearchInput, Select } from "@/shared/ui/form-controls";
import { Page } from "@/shared/ui/page";
import { Skeleton } from "@/shared/ui/skeleton";
import { fetchMaps, fetchPlacesInBounds, findPlaces } from "@/features/orbis/api/orbis.service";
import { orbisKeys } from "@/features/orbis/api/orbis.queries";
import type { MapFile, Place } from "@/features/orbis/types/orbis";
import { useLibraryAvailable } from "@/features/orbis/hooks/useOrbis";
import { LibraryUnavailable } from "../components/library-unavailable";
import { MapEngine, type MapViewState } from "../map/map-engine";
import { TileType } from "../map/pmtiles";
import { describePlace } from "../utils/places";
import styles from "../orbis.module.css";

/** Markers for articles appear once the view is about a region, not a continent. */
const MARKER_MIN_ZOOM = 8;
const PLACE_INDEX_POLL_MS = 5_000;
const TILE_TYPES: Record<MapFile["tileType"], number> = {
  Unknown: TileType.Unknown,
  Mvt: TileType.Mvt,
  Png: TileType.Png,
  Jpeg: TileType.Jpeg,
  Webp: TileType.Webp,
  Avif: TileType.Avif,
};

/** The offline world map: PMTiles from the library's maps folder, with library articles as places on it. */
export function MapView() {
  const { data: status, available } = useLibraryAvailable();
  const { data: maps, isLoading } = useQuery({
    queryKey: [...orbisKeys.all, "maps"],
    queryFn: fetchMaps,
    enabled: available === true,
    // While a map's place names are being read, look again so search works as soon as they are in.
    refetchInterval: (query) => (query.state.data?.some((m) => m.placeIndex === null || m.placeIndex === "Running") ? PLACE_INDEX_POLL_MS : false),
  });
  const [selected, setSelected] = useState<string | null>(null);
  const map = maps?.find((m) => m.fileName === selected) ?? maps?.[0];

  return (
    <Page
      title="Map"
      subtitle="The world offline, with the library's articles on it"
      width="full"
      scroll={false}
      actions={
        maps && maps.length > 1 ? (
          <Select value={map?.fileName} onChange={(e) => setSelected(e.target.value)} aria-label="Map">
            {maps.map((m) => (
              <option key={m.fileName} value={m.fileName}>
                {m.name}
              </option>
            ))}
          </Select>
        ) : null
      }
    >
      {status && !available && <LibraryUnavailable status={status} />}
      {available && isLoading && <Skeleton height={320} />}
      {maps && !map && (
        <EmptyState
          icon={<MapIcon />}
          title="No offline map yet"
          hint="Copy a Protomaps .pmtiles file into the library's maps folder: the planet build from build.protomaps.com (~120 GB), or a region cut with `pmtiles extract`."
        />
      )}
      {map && <MapCanvas key={map.fileName} map={map} />}
    </Page>
  );
}

function MapCanvas({ map }: { map: MapFile }) {
  const canvas = useRef<HTMLCanvasElement>(null);
  const engine = useRef<MapEngine | null>(null);
  const navigate = useNavigate();
  const [params, setParams] = useSearchParams();
  const [idleView, setIdleView] = useState<MapViewState | null>(null);

  const initial = useMemo(() => {
    const lat = Number(params.get("lat"));
    const lon = Number(params.get("lon"));
    const z = Number(params.get("z"));
    return params.has("lat") && params.has("lon") && Number.isFinite(lat) && Number.isFinite(lon)
      ? { longitude: lon, latitude: lat, zoom: Number.isFinite(z) && params.has("z") ? z : 12 }
      : { longitude: map.center[0], latitude: map.center[1], zoom: map.centerZoom || 2 };
    // The URL is read once, when the map opens; afterwards the map writes it.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [map.fileName]);

  // The engine is made once per map file; a refetched listing (new place count) must not rebuild it.
  const { fileName, tileType, minZoom, maxZoom } = map;
  useEffect(() => {
    if (!canvas.current) return;
    const instance = new MapEngine(canvas.current, {
      fileName,
      tileType: TILE_TYPES[tileType],
      minZoom,
      maxZoom,
      onViewIdle: setIdleView,
      onMarkerClick: (marker) => navigate(marker.id),
    });
    instance.setView(initial.longitude, initial.latitude, initial.zoom);
    engine.current = instance;
    return () => {
      instance.destroy();
      engine.current = null;
    };
  }, [fileName, tileType, minZoom, maxZoom, initial, navigate]);

  // Remember the view in the URL (replace: panning must not flood the history), and load the markers for it.
  useEffect(() => {
    if (!idleView) return;
    setParams(
      (current) => {
        current.set("lat", idleView.latitude.toFixed(5));
        current.set("lon", idleView.longitude.toFixed(5));
        current.set("z", idleView.zoom.toFixed(1));
        return current;
      },
      { replace: true },
    );
  }, [idleView, setParams]);

  const bounds = idleView && idleView.zoom >= MARKER_MIN_ZOOM ? idleView.bounds.map((v) => Number(v.toFixed(3))) : null;
  const { data: places } = useQuery({
    queryKey: [...orbisKeys.all, "places-in-bounds", bounds],
    queryFn: () => fetchPlacesInBounds(bounds as [number, number, number, number]),
    enabled: bounds !== null,
    staleTime: 60_000,
  });

  useEffect(() => {
    engine.current?.setMarkers(
      bounds && places ? places.flatMap((p) => (p.link ? [{ id: p.link, latitude: p.latitude, longitude: p.longitude, title: p.title }] : [])) : [],
    );
  }, [places, bounds]);

  return (
    <div className={styles.map}>
      <PlaceSearch map={map} onPick={(place) => engine.current?.setView(place.longitude, place.latitude, place.zoom)} />
      <canvas ref={canvas} className={styles.mapCanvas} aria-label="Offline map" role="img" data-testid="orbis-map" />
      <span className={styles.mapAttribution}>© OpenStreetMap contributors</span>
    </div>
  );
}

export function PlaceSearch({ map, onPick }: { map: MapFile; onPick: (place: Place) => void }) {
  const [text, setText] = useState("");
  const [active, setActive] = useState(0);
  const q = useDebouncedValue(text.trim(), 200);
  const searching = q.length >= 2;
  const { data: places, isFetching } = useQuery({
    queryKey: [...orbisKeys.all, "places", map.fileName, q],
    queryFn: () => findPlaces(q, map.fileName),
    enabled: searching,
    placeholderData: (previous) => previous,
  });

  const pick = (place: Place) => {
    onPick(place);
    setText("");
    setActive(0);
  };

  const onKeyDown = (event: React.KeyboardEvent<HTMLInputElement>) => {
    const count = places?.length ?? 0;
    if (event.key === "ArrowDown" && count > 0) {
      event.preventDefault();
      setActive((i) => (i + 1) % count);
    } else if (event.key === "ArrowUp" && count > 0) {
      event.preventDefault();
      setActive((i) => (i - 1 + count) % count);
    } else if (event.key === "Enter" && searching && places?.[active]) {
      event.preventDefault();
      pick(places[active]);
    } else if (event.key === "Escape") {
      setText("");
    }
  };

  const results = searching ? places : undefined;
  const reading = map.placeIndex === null || map.placeIndex === "Running";

  return (
    <div className={styles.mapSearch}>
      <SearchInput
        value={text}
        onChange={(e) => {
          setText(e.target.value);
          setActive(0);
        }}
        onKeyDown={onKeyDown}
        placeholder={reading ? "Find a place (reading this map's places…)" : "Find a place"}
        aria-label="Find a place"
        role="combobox"
        aria-expanded={!!results?.length}
        aria-controls="orbis-map-places"
        aria-activedescendant={results?.[active] ? `orbis-map-place-${active}` : undefined}
        aria-autocomplete="list"
        data-testid="orbis-map-search"
      />
      {results && results.length > 0 && (
        <ul id="orbis-map-places" role="listbox" aria-label="Places" className={styles.mapSuggestions}>
          {results.map((place, index) => (
            <li
              key={`${place.kind}-${place.title}-${place.latitude}-${place.longitude}`}
              id={`orbis-map-place-${index}`}
              role="option"
              aria-selected={index === active}
              className={styles.mapSuggestion}
              onMouseDown={(e) => e.preventDefault()}
              onMouseEnter={() => setActive(index)}
              onClick={() => pick(place)}
              data-testid="orbis-map-place"
            >
              <span className={styles.mapSuggestionTitle}>{place.title}</span>
              <span className={styles.mapSuggestionDetail}>{describePlace(place)}</span>
            </li>
          ))}
        </ul>
      )}
      {results && results.length === 0 && !isFetching && (
        <p className={styles.mapSearchNote} role="status" data-testid="orbis-map-no-places">
          {reading
            ? "This map's place names are still being read. Try again in a moment."
            : map.placeIndex === "Completed"
              ? `No place called "${q}" on this map.`
              : `This map has no place names to search, and no library article called "${q}" has coordinates.`}
        </p>
      )}
    </div>
  );
}
