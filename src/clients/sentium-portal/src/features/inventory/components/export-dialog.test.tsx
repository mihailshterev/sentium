import { describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { ExportDialog, MAX_EXPORT_ASSETS } from "./export-dialog";

const filters = { q: "", locationId: "garage", tags: ["power"], sort: "Name" as const };

const renderDialog = (props: Partial<React.ComponentProps<typeof ExportDialog>> = {}) =>
  render(<ExportDialog filters={filters} totalCount={3} hasFilters onClose={vi.fn()} {...props} />);

const actionLink = (name: RegExp) => screen.getByRole("link", { name });

describe("ExportDialog", () => {
  it("downloads Excel with the current filters by default", () => {
    renderDialog();

    expect(screen.getByText(/the 3 assets shown/)).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: /Excel workbook/ })).toBeChecked();
    const href = new URL(actionLink(/Download/).getAttribute("href")!, "http://x");
    expect(href.pathname).toBe("/api/locus/export");
    expect(href.searchParams.get("format")).toBe("xlsx");
    expect(href.searchParams.get("locationId")).toBe("garage");
    expect(href.searchParams.getAll("tag")).toEqual(["power"]);
    expect(href.searchParams.has("includePrivate")).toBe(false);
    expect(actionLink(/Download/)).toHaveAttribute("download");
  });

  it("switches format and adds private notes only when opted in", () => {
    renderDialog();

    fireEvent.click(screen.getByRole("radio", { name: /CSV/ }));
    fireEvent.click(screen.getByRole("switch", { name: "Include private notes" }));

    const href = new URL(actionLink(/Download/).getAttribute("href")!, "http://x");
    expect(href.searchParams.get("format")).toBe("csv");
    expect(href.searchParams.get("includePrivate")).toBe("true");
  });

  it("opens the printable view in a new tab with the page-URL filters", () => {
    renderDialog();

    fireEvent.click(screen.getByRole("radio", { name: /Print \/ PDF/ }));
    fireEvent.click(screen.getByRole("switch", { name: "Include private notes" }));

    const link = actionLink(/Open printable view/);
    expect(link).toHaveAttribute("href", "/inventory/print?location=garage&tag=power&private=true");
    expect(link).toHaveAttribute("target", "_blank");
  });

  it("refuses an export larger than the server allows", () => {
    renderDialog({ totalCount: MAX_EXPORT_ASSETS + 1 });

    expect(screen.queryByRole("link", { name: /Download/ })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Download/ })).toBeDisabled();
    expect(screen.getByText(/Narrow the filters/)).toBeInTheDocument();
  });

  it("says it exports everything when nothing is filtered", () => {
    renderDialog({ filters: { q: "", sort: "Name" }, hasFilters: false, totalCount: 1 });

    expect(screen.getByText(/all 1 asset,/)).toBeInTheDocument();
  });
});
