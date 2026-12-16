import { beforeEach, describe, expect, it, vi } from "vitest";
import { fireEvent, render, screen, within } from "@testing-library/react";
import { MemoryRouter } from "react-router";
import * as hooks from "../hooks/useInventory";
import type { ExportedAsset, InventoryExport } from "../types/inventory";
import { InventoryPrintView } from "./inventory-print-view";

vi.mock("../hooks/useInventory", () => ({ useInventoryExport: vi.fn() }));

const exported = (overrides: Partial<ExportedAsset>): ExportedAsset => ({
  id: "a1",
  displayName: "Cordless drill",
  category: "Tools",
  locationId: "garage",
  locationPath: "Home › Garage",
  manufacturer: "Bosch",
  modelNumber: "GSR 18V",
  serialNumber: "SN-1",
  purchaseDate: "2024-03-01",
  lastServicedDate: null,
  warrantyInfo: "2 years",
  physicalDescription: null,
  instructions: null,
  agentInstructions: null,
  isAgentAccessible: true,
  tags: ["power", "diy"],
  attachments: [],
  createdAt: "2026-12-01T10:00:00Z",
  createdBy: "alice",
  updatedAt: "2026-12-01T10:00:00Z",
  updatedBy: "alice",
  ...overrides,
});

const data = (overrides: Partial<InventoryExport> = {}): InventoryExport => ({
  schemaVersion: 1,
  exportedAt: "2026-12-16T09:30:00Z",
  exportedBy: "alice",
  includesPrivateFields: false,
  locations: [
    { id: "garage", parentId: "home", name: "Garage", path: "Home › Garage", description: null, accessNotes: null, createdAt: "", updatedAt: "" },
    { id: "kitchen", parentId: "home", name: "Kitchen", path: "Home › Kitchen", description: null, accessNotes: null, createdAt: "", updatedAt: "" },
  ],
  assets: [
    exported({ id: "a2", displayName: "Kettle", locationId: "kitchen", locationPath: "Home › Kitchen", tags: [] }),
    exported({ physicalDescription: "Green case" }),
  ],
  ...overrides,
});

const renderAt = (url: string) =>
  render(
    <MemoryRouter initialEntries={[url]}>
      <InventoryPrintView />
    </MemoryRouter>,
  );

describe("InventoryPrintView", () => {
  beforeEach(() => {
    vi.mocked(hooks.useInventoryExport).mockReturnValue({ data: data(), isLoading: false, error: null });
  });

  it("groups the assets by location path and prints on request", () => {
    const print = vi.spyOn(window, "print").mockImplementation(() => {});
    renderAt("/inventory/print?category=Tools");

    expect(hooks.useInventoryExport).toHaveBeenCalledWith(expect.objectContaining({ category: "Tools" }), false);
    expect(screen.getByText(/category Tools · 2 items/)).toBeInTheDocument();

    const groups = screen.getAllByRole("region");
    expect(groups.map((g) => within(g).getByRole("heading").textContent)).toEqual(["Home › Garage", "Home › Kitchen"]);
    const drill = screen.getByTestId("print-asset-Cordless drill");
    expect(within(drill).getByText("Bosch GSR 18V")).toBeInTheDocument();
    expect(within(drill).getByText("power, diy")).toBeInTheDocument();
    expect(within(drill).getByText("Green case")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: /Print \/ Save as PDF/ }));
    expect(print).toHaveBeenCalled();
  });

  it("shows private notes only when the export carries them", () => {
    vi.mocked(hooks.useInventoryExport).mockReturnValue({
      data: data({
        includesPrivateFields: true,
        locations: [
          { id: "garage", parentId: null, name: "Garage", path: "Home › Garage", description: null, accessNotes: "Code 1234", createdAt: "", updatedAt: "" },
        ],
        assets: [exported({ agentInstructions: "Lend only to Sam" })],
      }),
      isLoading: false,
      error: null,
    });

    renderAt("/inventory/print?private=true");

    expect(hooks.useInventoryExport).toHaveBeenCalledWith(expect.anything(), true);
    expect(screen.getByText("Code 1234")).toBeInTheDocument();
    expect(screen.getByText("Assistant notes: Lend only to Sam")).toBeInTheDocument();
  });

  it("says when nothing matches", () => {
    vi.mocked(hooks.useInventoryExport).mockReturnValue({ data: data({ assets: [] }), isLoading: false, error: null });

    renderAt("/inventory/print");

    expect(screen.getByText("No assets match these filters.")).toBeInTheDocument();
    expect(screen.getByText(/All assets · 0 items/)).toBeInTheDocument();
  });
});
