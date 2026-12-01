import { beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import * as service from "@/features/orbis/api/orbis.service";
import type { Book } from "@/features/orbis/types/orbis";
import { LibraryView } from "./library-view";

vi.mock("@/features/orbis/api/orbis.service", async (importOriginal) => {
  const actual = await importOriginal<typeof service>();
  return { ...actual, fetchLibraryStatus: vi.fn(), fetchBooks: vi.fn(), searchLibrary: vi.fn(), rescanLibrary: vi.fn() };
});

const wikipedia: Book = {
  id: "b1",
  slug: "wikipedia_en_all_maxi",
  fileName: "wikipedia_en_all_maxi_2026-08.zim",
  title: "Wikipedia",
  description: "The free encyclopedia",
  language: "eng",
  flavour: "maxi",
  date: "2026-08-01",
  articleCount: 6_800_000,
  mediaCount: 5_000_000,
  sizeBytes: 110 * 1024 ** 3,
  hasIllustration: false,
  fullTextSearch: true,
  status: "Active",
  source: "Sideloaded",
  lastError: null,
  addedAt: "2026-11-01T00:00:00Z",
  lastVerifiedAt: null,
  indexState: "Completed",
  indexedArticles: 6_800_000,
  indexTotal: 6_800_000,
  update: null,
};

function renderView(path = "/orbis") {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter initialEntries={[path]}>
        <LibraryView />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe("LibraryView", () => {
  beforeEach(() => {
    vi.mocked(service.fetchLibraryStatus).mockResolvedValue({ configured: true, enabled: true, serverReachable: true, activeBooks: 1, totalArticles: 6_800_000 });
    vi.mocked(service.fetchBooks).mockResolvedValue([wikipedia]);
    vi.mocked(service.searchLibrary).mockResolvedValue([]);
  });

  it("explains how to switch the library on when it is not set up", async () => {
    vi.mocked(service.fetchLibraryStatus).mockResolvedValue({ configured: false, enabled: false, serverReachable: false, activeBooks: 0, totalArticles: 0 });

    renderView();

    expect(await screen.findByText("The offline library is not set up")).toBeInTheDocument();
    expect(service.fetchBooks).not.toHaveBeenCalled();
  });

  it("shows the shelf with each book linking to its reader", async () => {
    renderView();

    const book = await screen.findByTestId("orbis-book");
    expect(within(book).getByText("Wikipedia")).toBeInTheDocument();
    expect(within(book).getByText(/110\.0 GB/)).toBeInTheDocument();
    expect(book).toHaveAttribute("href", "/orbis/read/wikipedia_en_all_maxi/");
  });

  it("shows indexing progress as a short badge on its own row", async () => {
    vi.mocked(service.fetchBooks).mockResolvedValue([{ ...wikipedia, indexState: "Running", indexedArticles: 952_000, indexTotal: 6_800_000 }]);

    renderView();

    const badge = await screen.findByText("indexing 14%");
    expect(badge).toHaveAttribute("title", expect.stringContaining("search by meaning"));
  });

  it("searches as the user types and links results to the reader", async () => {
    vi.mocked(service.searchLibrary).mockResolvedValue([
      {
        book: "wikipedia_en_all_maxi",
        bookTitle: "Wikipedia",
        article: "Water_purification",
        title: "Water purification",
        snippet: "Boiling water kills most pathogens",
        link: "/orbis/read/wikipedia_en_all_maxi/Water_purification",
      },
    ]);

    renderView();
    fireEvent.change(await screen.findByTestId("orbis-search"), { target: { value: "boiling water" } });

    const result = await screen.findByTestId("orbis-result");
    expect(result).toHaveAttribute("href", "/orbis/read/wikipedia_en_all_maxi/Water_purification");
    expect(within(result).getByText("Boiling water kills most pathogens")).toBeInTheDocument();
    await waitFor(() => expect(service.searchLibrary).toHaveBeenCalledWith("boiling water", undefined));
  });

  it("says the library is switched off and loads nothing else", async () => {
    vi.mocked(service.fetchLibraryStatus).mockResolvedValue({ configured: true, enabled: false, serverReachable: false, activeBooks: 0, totalArticles: 0 });

    renderView();

    expect(await screen.findByText("The offline library is switched off")).toBeInTheDocument();
    expect(service.fetchBooks).not.toHaveBeenCalled();
  });

  it("warns when the library server does not answer", async () => {
    vi.mocked(service.fetchLibraryStatus).mockResolvedValue({ configured: true, enabled: true, serverReachable: false, activeBooks: 1, totalArticles: 1 });

    renderView();

    expect(await screen.findByText(/is not answering/)).toBeInTheDocument();
  });
});
