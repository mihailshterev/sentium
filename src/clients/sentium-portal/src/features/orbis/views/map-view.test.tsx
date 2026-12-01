import { beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import * as service from "@/features/orbis/api/orbis.service";
import type { MapFile, Place } from "@/features/orbis/types/orbis";
import { describePlace } from "../utils/places";
import { PlaceSearch } from "./map-view";

vi.mock("@/features/orbis/api/orbis.service", async (importOriginal) => {
  const actual = await importOriginal<typeof service>();
  return { ...actual, findPlaces: vi.fn() };
});

const map = (overrides: Partial<MapFile> = {}): MapFile => ({
  name: "bulgaria",
  fileName: "bulgaria.pmtiles",
  sizeBytes: 490_000_000,
  tileType: "Mvt",
  tileCompression: 2,
  minZoom: 0,
  maxZoom: 15,
  bounds: [22.3, 41.2, 28.7, 44.3],
  center: [25.5, 42.75],
  centerZoom: 7,
  url: "/api/orbis/maps/bulgaria.pmtiles",
  placeIndex: "Completed",
  placeCount: 17_490,
  ...overrides,
});

const place = (overrides: Partial<Place>): Place => ({
  title: "Sofia",
  localName: "София",
  kind: "locality",
  kindDetail: "city",
  latitude: 42.6977,
  longitude: 23.3219,
  zoom: 11,
  book: null,
  article: null,
  link: null,
  ...overrides,
});

function renderSearch(file: MapFile, onPick = vi.fn()) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={queryClient}>
      <PlaceSearch map={file} onPick={onPick} />
    </QueryClientProvider>,
  );
  return onPick;
}

describe("describePlace", () => {
  it("names the kind of place and its local name", () => {
    expect(describePlace(place({}))).toBe("City · София");
    expect(describePlace(place({ kind: "neighbourhood", kindDetail: null, localName: null }))).toBe("Neighbourhood");
    expect(describePlace(place({ kind: "macrohood", kindDetail: null, localName: null }))).toBe("District");
    expect(describePlace(place({ kind: "article", link: "/orbis/read/wiki/Sofia" }))).toBe("Library article");
  });
});

describe("PlaceSearch", () => {
  beforeEach(() => vi.mocked(service.findPlaces).mockReset());

  it("searches the map on screen and flies to the place picked with the keyboard", async () => {
    vi.mocked(service.findPlaces).mockResolvedValue([place({}), place({ title: "Sofia Airport", localName: null, kindDetail: "aerodrome" })]);
    const onPick = renderSearch(map());

    const input = screen.getByTestId("orbis-map-search");
    fireEvent.change(input, { target: { value: "sof" } });

    expect(await screen.findAllByTestId("orbis-map-place")).toHaveLength(2);
    expect(service.findPlaces).toHaveBeenCalledWith("sof", "bulgaria.pmtiles");
    expect(screen.getByText("City · София")).toBeInTheDocument();

    fireEvent.keyDown(input, { key: "ArrowDown" });
    fireEvent.keyDown(input, { key: "Enter" });
    expect(onPick).toHaveBeenCalledWith(expect.objectContaining({ title: "Sofia Airport" }));
    expect(input).toHaveValue("");
  });

  it("says when nothing matches", async () => {
    vi.mocked(service.findPlaces).mockResolvedValue([]);
    renderSearch(map());

    fireEvent.change(screen.getByTestId("orbis-map-search"), { target: { value: "atlantis" } });

    expect(await screen.findByTestId("orbis-map-no-places")).toHaveTextContent('No place called "atlantis" on this map.');
  });

  it("explains an empty result while the map's places are still being read", async () => {
    vi.mocked(service.findPlaces).mockResolvedValue([]);
    renderSearch(map({ placeIndex: "Running", placeCount: 0 }));

    fireEvent.change(screen.getByTestId("orbis-map-search"), { target: { value: "sofia" } });

    await waitFor(() => expect(screen.getByTestId("orbis-map-no-places")).toHaveTextContent(/still being read/));
  });
});
