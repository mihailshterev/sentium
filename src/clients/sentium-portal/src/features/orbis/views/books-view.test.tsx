import { beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import * as service from "@/features/orbis/api/orbis.service";
import type { Book } from "@/features/orbis/types/orbis";
import { BooksView } from "./books-view";

vi.mock("@/shared/auth/hooks/useRole", () => ({
  useRole: () => ({ isSovereign: true, roles: ["Sovereign"], isAuthenticated: true, isMemberOrAbove: true }),
}));

vi.mock("@/features/orbis/api/orbis.service", async (importOriginal) => {
  const actual = await importOriginal<typeof service>();
  return { ...actual, fetchLibraryStatus: vi.fn(), fetchBooks: vi.fn(), deleteBook: vi.fn(), refreshCatalog: vi.fn(), queueDownload: vi.fn() };
});

const book = (overrides: Partial<Book>): Book => ({
  id: "b1",
  slug: "wikipedia_en_all_maxi",
  fileName: "wikipedia_en_all_maxi_2026-11.zim",
  title: "Wikipedia",
  description: "",
  language: "eng",
  flavour: "maxi",
  date: "2026-11-01",
  articleCount: 6_800_000,
  mediaCount: 0,
  sizeBytes: 110 * 1024 ** 3,
  hasIllustration: false,
  fullTextSearch: true,
  status: "Active",
  source: "Catalog",
  lastError: null,
  addedAt: "2026-11-01T00:00:00Z",
  lastVerifiedAt: "2026-11-01T00:00:00Z",
  indexState: "Completed",
  indexedArticles: 1,
  indexTotal: 1,
  update: null,
  ...overrides,
});

function renderView() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <MemoryRouter>
        <BooksView />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe("BooksView", () => {
  beforeEach(() => {
    vi.mocked(service.fetchLibraryStatus).mockResolvedValue({ configured: true, enabled: true, serverReachable: true, activeBooks: 1, totalArticles: 1 });
    vi.mocked(service.deleteBook).mockResolvedValue(undefined);
  });

  it("deletes a book after confirming, mentioning the older build that takes over", async () => {
    vi.mocked(service.fetchBooks).mockResolvedValue([
      book({}),
      book({ id: "b0", fileName: "wikipedia_en_all_maxi_2026-05.zim", date: "2026-05-01", status: "Superseded" }),
    ]);

    renderView();

    const [current] = await screen.findAllByTestId("orbis-book");
    fireEvent.click(within(current).getByTestId("orbis-book-delete"));

    expect(await screen.findByText(/frees 110\.0 GB/)).toBeInTheDocument();
    expect(screen.getByText(/older build of this book on disk is served instead/)).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Delete book" }));
    await waitFor(() => expect(service.deleteBook).toHaveBeenCalled());
    expect(vi.mocked(service.deleteBook).mock.calls[0][0]).toBe("b1");
  });

  it("checks for updates only when asked, and updates a book from its card", async () => {
    vi.mocked(service.fetchBooks).mockResolvedValue([book({ update: { catalogEntryId: "e9", date: "2026-12-01", sizeBytes: 111 * 1024 ** 3, downloadId: null } })]);
    vi.mocked(service.refreshCatalog).mockResolvedValue({ refreshedAt: "2026-12-01T10:00:00Z", lastAttemptAt: "2026-12-01T10:00:00Z", lastError: null, entryCount: 3691 });
    vi.mocked(service.queueDownload).mockResolvedValue({} as never);

    renderView();

    expect(await screen.findByText("1 update available.")).toBeInTheDocument();
    expect(service.refreshCatalog).not.toHaveBeenCalled();

    fireEvent.click(screen.getByTestId("orbis-check-updates"));
    await waitFor(() => expect(service.refreshCatalog).toHaveBeenCalled());

    fireEvent.click(screen.getByTestId("orbis-book-update"));
    await waitFor(() => expect(service.queueDownload).toHaveBeenCalled());
    expect(vi.mocked(service.queueDownload).mock.calls[0][0]).toBe("e9");
    expect(screen.getByTestId("orbis-book-update")).toHaveTextContent("Update to 2026-12 (111.0 GB)");
  });

  it("offers Open only for books that are served", async () => {
    vi.mocked(service.fetchBooks).mockResolvedValue([book({}), book({ id: "b2", fileName: "broken.zim", status: "Corrupt" })]);

    renderView();

    const [served, damaged] = await screen.findAllByTestId("orbis-book");
    expect(within(served).getByRole("link", { name: "Open" })).toHaveAttribute("href", "/orbis/read/wikipedia_en_all_maxi/");
    expect(within(damaged).queryByRole("link", { name: "Open" })).toBeNull();
    expect(within(damaged).getByTestId("orbis-book-delete")).toBeInTheDocument();
  });
});
