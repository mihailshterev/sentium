import { useEffect, useMemo } from "react";
import { useSearchParams } from "react-router";
import { Printer } from "lucide-react";
import styles from "../inventory-print.module.css";
import { Button } from "@/shared/ui/button";
import { SkeletonText } from "@/shared/ui/skeleton";
import { StatusMessage } from "@/shared/ui/status-message";
import { formatDateTimeShort } from "@/shared/utils/formatters";
import { parseFilterParams } from "../hooks/useAssetFilterParams";
import { useInventoryExport } from "../hooks/useInventory";
import type { AssetFilters, ExportedAsset, InventoryExport } from "../types/inventory";

const COLUMNS = ["Name", "Category", "Make / model", "Serial number", "Purchased", "Warranty", "Tags"];

interface LocationGroup {
  id: string;
  path: string;
  accessNotes: string | null;
  assets: ExportedAsset[];
}

const plural = (n: number) => `${n.toLocaleString()} item${n === 1 ? "" : "s"}`;

/** Assets grouped by location (in the export's sort order within a group), groups ordered by path. */
function groupByLocation(data: InventoryExport): LocationGroup[] {
  const accessNotes = new Map(data.locations.map((l) => [l.id, l.accessNotes]));
  const groups = new Map<string, LocationGroup>();

  for (const asset of data.assets) {
    let group = groups.get(asset.locationId);
    if (!group) {
      group = {
        id: asset.locationId,
        path: asset.locationPath,
        accessNotes: accessNotes.get(asset.locationId) ?? null,
        assets: [],
      };
      groups.set(asset.locationId, group);
    }
    group.assets.push(asset);
  }

  return [...groups.values()].sort((a, b) => a.path.localeCompare(b.path));
}

function describeFilters(filters: AssetFilters, data: InventoryExport): string {
  const parts: string[] = [];
  if (filters.locationId) {
    const path = data.locations.find((l) => l.id === filters.locationId)?.path ?? "the selected location";
    parts.push(filters.includeSubLocations === false ? `Directly in ${path}` : `In ${path}`);
  }
  const q = filters.q?.trim();
  if (q) parts.push(`matching “${q}”`);
  if (filters.category) parts.push(`category ${filters.category}`);
  if (filters.tags?.length) parts.push(`tagged ${filters.tags.join(", ")}`);
  if (filters.agentAccessible != null) parts.push(filters.agentAccessible ? "shared with assistants" : "private");
  return parts.length > 0 ? parts.join(", ") : "All assets";
}

function AssetRows({ asset }: { asset: ExportedAsset }) {
  const makeModel = [asset.manufacturer, asset.modelNumber].filter(Boolean).join(" ");
  const details = [
    asset.physicalDescription,
    asset.agentInstructions ? `Assistant notes: ${asset.agentInstructions}` : null,
  ].filter((d): d is string => !!d);

  return (
    <tbody className={styles.asset} data-testid={`print-asset-${asset.displayName}`}>
      <tr>
        <td className={styles.name}>{asset.displayName}</td>
        <td>{asset.category}</td>
        <td>{makeModel}</td>
        <td className={styles.mono}>{asset.serialNumber}</td>
        <td className={styles.nowrap}>{asset.purchaseDate}</td>
        <td>{asset.warrantyInfo}</td>
        <td>{asset.tags.join(", ")}</td>
      </tr>
      {details.length > 0 && (
        <tr className={styles.details}>
          <td colSpan={COLUMNS.length}>
            {details.map((detail) => (
              <p key={detail}>{detail}</p>
            ))}
          </td>
        </tr>
      )}
    </tbody>
  );
}

/**
 * Printable inventory list (outside the app shell). The browser's print dialog turns it into a PDF, which
 * handles any script and paginates the table, unlike a server-rendered PDF with built-in fonts.
 */
export function InventoryPrintView() {
  const [params] = useSearchParams();
  const filters = useMemo(() => parseFilterParams(params), [params]);
  const includePrivate = params.get("private") === "true";

  const { data, isLoading, error } = useInventoryExport(filters, includePrivate);
  const groups = useMemo(() => (data ? groupByLocation(data) : []), [data]);

  // The title is the default file name of "Save as PDF".
  useEffect(() => {
    const previous = document.title;
    document.title = `Inventory ${new Date().toISOString().slice(0, 10)}`;
    return () => {
      document.title = previous;
    };
  }, []);

  return (
    <main className={styles.page}>
      <header className={styles.header}>
        <div>
          <h1 className={styles.title}>Household inventory</h1>
          {data && (
            <p className={styles.meta}>
              {describeFilters(filters, data)} · {plural(data.assets.length)} · Exported{" "}
              {formatDateTimeShort(data.exportedAt)}
              {data.exportedBy ? ` by ${data.exportedBy}` : ""}
            </p>
          )}
        </div>
        <Button
          variant="primary"
          icon={<Printer size={15} />}
          onClick={() => window.print()}
          disabled={!data}
          className={styles.noPrint}
        >
          Print / Save as PDF
        </Button>
      </header>

      {isLoading && <SkeletonText lines={6} />}
      {error && (
        <StatusMessage
          variant="error"
          message={error instanceof Error ? error.message : "Failed to load the inventory."}
        />
      )}
      {data && groups.length === 0 && <p className={styles.empty}>No assets match these filters.</p>}

      {groups.map((group) => (
        <section key={group.id} className={styles.group} aria-label={group.path}>
          <h2 className={styles.groupTitle}>{group.path}</h2>
          {group.accessNotes && (
            <p className={styles.note}>
              <strong>Access:</strong> {group.accessNotes}
            </p>
          )}
          <table className={styles.table}>
            <thead>
              <tr>
                {COLUMNS.map((column) => (
                  <th key={column} scope="col">
                    {column}
                  </th>
                ))}
              </tr>
            </thead>
            {group.assets.map((asset) => (
              <AssetRows key={asset.id} asset={asset} />
            ))}
          </table>
        </section>
      ))}
    </main>
  );
}
