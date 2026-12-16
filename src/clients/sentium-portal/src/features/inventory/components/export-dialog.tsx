import { useState } from "react";
import { Download, FileBraces, FileSpreadsheet, FileText, Printer } from "lucide-react";
import styles from "../inventory.module.css";
import { Button, buttonClass } from "@/shared/ui/button";
import { Dialog } from "@/shared/ui/dialog";
import { SwitchRow } from "@/shared/ui/form-controls";
import { StatusMessage } from "@/shared/ui/status-message";
import { exportUrl } from "../api/inventory.service";
import { applyFilterParams } from "../hooks/useAssetFilterParams";
import type { AssetFilters, ExportFormat } from "../types/inventory";

/** Mirrors LocusLimits.MaxExportAssets: the server refuses larger exports. */
export const MAX_EXPORT_ASSETS = 10_000;

type ExportChoice = ExportFormat | "print";

const CHOICES: { value: ExportChoice; label: string; hint: string; icon: React.ReactNode }[] = [
  {
    value: "xlsx",
    label: "Excel workbook",
    hint: "Assets and locations sheets, with filters and real date cells.",
    icon: <FileSpreadsheet />,
  },
  { value: "csv", label: "CSV", hint: "The assets as plain text, for any spreadsheet or script.", icon: <FileText /> },
  { value: "json", label: "JSON", hint: "Everything, structured: for backups and other tools.", icon: <FileBraces /> },
  {
    value: "print",
    label: "Print / PDF",
    hint: "A printable list; choose “Save as PDF” in the print dialog.",
    icon: <Printer />,
  },
];

const plural = (n: number) => `${n.toLocaleString()} asset${n === 1 ? "" : "s"}`;

function printUrl(filters: AssetFilters, includePrivate: boolean): string {
  const params = applyFilterParams(new URLSearchParams(), filters);
  if (includePrivate) params.set("private", "true");
  const query = params.toString();
  return query ? `/inventory/print?${query}` : "/inventory/print";
}

interface ExportDialogProps {
  filters: AssetFilters;
  totalCount: number;
  hasFilters: boolean;
  onClose: () => void;
}

export function ExportDialog({ filters, totalCount, hasFilters, onClose }: ExportDialogProps) {
  const [choice, setChoice] = useState<ExportChoice>("xlsx");
  const [includePrivate, setIncludePrivate] = useState(false);

  const tooMany = totalCount > MAX_EXPORT_ASSETS;
  const isPrint = choice === "print";
  const href = isPrint ? printUrl(filters, includePrivate) : exportUrl(filters, choice, includePrivate);
  const scope = hasFilters || filters.locationId ? `the ${plural(totalCount)} shown` : `all ${plural(totalCount)}`;

  return (
    <Dialog
      open
      onClose={onClose}
      title="Export inventory"
      description={`Exports ${scope}, with the current filters and sort order.`}
      icon={<Download />}
      footer={
        <>
          <Button variant="ghost" onClick={onClose}>
            Close
          </Button>
          {tooMany ? (
            <Button variant="primary" disabled icon={<Download size={15} />}>
              Download
            </Button>
          ) : isPrint ? (
            <a className={buttonClass({ variant: "primary" })} href={href} target="_blank" rel="noopener">
              <Printer size={15} aria-hidden="true" />
              Open printable view
            </a>
          ) : (
            <a className={buttonClass({ variant: "primary" })} href={href} download>
              <Download size={15} aria-hidden="true" />
              Download
            </a>
          )}
        </>
      }
    >
      <div className={styles.form}>
        <fieldset className={styles.exportFormats}>
          <legend className="visually-hidden">Format</legend>
          {CHOICES.map((c) => (
            <label key={c.value} className={styles.exportFormat}>
              <input
                type="radio"
                name="export-format"
                value={c.value}
                checked={choice === c.value}
                onChange={() => setChoice(c.value)}
              />
              <span className={styles.exportFormatIcon} aria-hidden="true">
                {c.icon}
              </span>
              <span className={styles.exportFormatText}>
                <strong>{c.label}</strong>
                <span>{c.hint}</span>
              </span>
            </label>
          ))}
        </fieldset>

        <SwitchRow
          label="Include private notes"
          description="Location access notes and agent instructions. Leave this off for a file you will share."
          checked={includePrivate}
          onChange={(e) => setIncludePrivate(e.target.checked)}
        />

        {tooMany && (
          <StatusMessage
            variant="error"
            message={`One export holds at most ${plural(MAX_EXPORT_ASSETS)}. Narrow the filters first.`}
          />
        )}
      </div>
    </Dialog>
  );
}
