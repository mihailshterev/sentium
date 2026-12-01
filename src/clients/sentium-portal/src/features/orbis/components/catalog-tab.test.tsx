import { beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import * as service from "@/features/orbis/api/orbis.service";
import type { BookDownload, CatalogEntry } from "@/features/orbis/types/orbis";
import { CatalogTab } from "./catalog-tab";
import { DownloadsTab } from "./downloads-tab";

vi.mock("@/features/orbis/api/orbis.service", async (importOriginal) => {
  const actual = await importOriginal<typeof service>();
  return {
    ...actual,
    fetchCatalog: vi.fn(),
    fetchCatalogStatus: vi.fn(),
    fetchCatalogFacets: vi.fn(),
    refreshCatalog: vi.fn(),
    queueDownload: vi.fn(),
    fetchDownloads: vi.fn(),
    changeDownload: vi.fn(),
  };
});

const entry: CatalogEntry = {
  id: "e1",
  name: "wikipedia_en_all",
  flavour: "maxi",
  title: "Wikipedia",
  summary: "The free encyclopedia",
  language: "eng",
  category: "wikipedia",
  articleCount: 6_800_000,
  mediaCount: 5_000_000,
  date: "2026-11-01",
  sizeBytes: 110 * 1024 ** 3,
  hasIllustration: false,
  install: "UpdateAvailable",
  installedDate: "2026-08-01",
  downloadId: null,
};

const download: BookDownload = {
  id: "d1",
  catalogEntryId: "e1",
  name: "wikipedia_en_all",
  flavour: "maxi",
  title: "Wikipedia",
  language: "eng",
  date: "2026-11-01",
  fileName: "wikipedia_en_all_maxi_2026-11.zim",
  totalBytes: 100 * 1024 ** 3,
  downloadedBytes: 25 * 1024 ** 3,
  state: "Running",
  attempts: 1,
  lastError: null,
  isUpdate: true,
  createdAt: "2026-11-29T10:00:00Z",
  updatedAt: "2026-11-29T10:00:00Z",
  completedAt: null,
};

function renderWith(node: React.ReactNode) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter>{node}</MemoryRouter>
    </QueryClientProvider>,
  );
}

describe("CatalogTab", () => {
  beforeEach(() => {
    vi.mocked(service.fetchCatalogStatus).mockResolvedValue({ refreshedAt: "2026-11-29T09:00:00Z", lastAttemptAt: "2026-11-29T09:00:00Z", lastError: null, entryCount: 3691 });
    vi.mocked(service.fetchCatalogFacets).mockResolvedValue({ languages: [{ value: "eng", count: 900 }], categories: [{ value: "wikipedia", count: 600 }] });
    vi.mocked(service.fetchCatalog).mockResolvedValue({ items: [entry], totalCount: 1, page: 1, pageSize: 30, totalPages: 1 });
    vi.mocked(service.queueDownload).mockResolvedValue(download);
  });

  it("offers an update for an older installed build and queues it", async () => {
    renderWith(<CatalogTab />);

    const card = await screen.findByTestId("orbis-catalog-entry");
    expect(within(card).getByText("update for 2026-08")).toBeInTheDocument();

    fireEvent.click(within(card).getByTestId("orbis-catalog-download"));
    await waitFor(() => expect(service.queueDownload).toHaveBeenCalled());
    expect(vi.mocked(service.queueDownload).mock.calls[0][0]).toBe("e1");
  });

  it("says the cached catalog is shown while offline", async () => {
    vi.mocked(service.fetchCatalogStatus).mockResolvedValue({ refreshedAt: "2026-11-01T09:00:00Z", lastAttemptAt: "2026-11-29T09:00:00Z", lastError: "No such host is known.", entryCount: 3691 });

    renderWith(<CatalogTab />);

    expect(await screen.findByText(/Showing the cached catalog/)).toBeInTheDocument();
  });
});

describe("DownloadsTab", () => {
  it("shows progress and pauses a running download", async () => {
    vi.mocked(service.fetchDownloads).mockResolvedValue([download]);
    vi.mocked(service.changeDownload).mockResolvedValue({ ...download, state: "Paused" });

    renderWith(<DownloadsTab />);

    const row = await screen.findByTestId("orbis-download");
    expect(within(row).getByText(/25\.0 GB of 100\.0 GB \(25%\)/)).toBeInTheDocument();
    fireEvent.click(within(row).getByRole("button", { name: /Pause/ }));
    await waitFor(() => expect(service.changeDownload).toHaveBeenCalledWith("d1", "pause"));
  });
});
