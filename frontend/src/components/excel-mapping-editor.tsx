"use client";

import { useEffect, useMemo, useState } from "react";
import { FieldMappingPanel } from "@/components/field-mapping-panel";
import { SqlResultsGrid } from "@/components/sql-results-grid";
import { Button } from "@/components/ui/button";
import type { ExcelPreviewResult, FieldMappingDto } from "@/lib/api";

export function ExcelMappingEditor({
  preview,
  mappings,
  onMappingsChange,
  onSheetOrHeaderChange,
  onRefreshSamples,
  busy = false,
}: {
  preview: ExcelPreviewResult;
  mappings: FieldMappingDto[];
  onMappingsChange: (next: FieldMappingDto[]) => void;
  onSheetOrHeaderChange: (sheetName: string, headerRow: number) => void;
  onRefreshSamples?: () => void;
  busy?: boolean;
}) {
  const [activeField, setActiveField] = useState<string | null>(null);
  const [sheetName, setSheetName] = useState(preview.selectedSheet);
  const [headerRow, setHeaderRow] = useState(preview.headerRow);

  useEffect(() => {
    setSheetName(preview.selectedSheet);
    setHeaderRow(preview.headerRow);
  }, [preview.selectedSheet, preview.headerRow]);

  const mappedHeaders = useMemo(() => {
    const set = new Set<string>();
    for (const m of mappings) {
      if (m.sourceColumn) set.add(m.sourceColumn);
    }
    return set;
  }, [mappings]);

  const activeHeader = useMemo(() => {
    if (!activeField) return null;
    return mappings.find((m) => m.targetField === activeField)?.sourceColumn ?? null;
  }, [activeField, mappings]);

  const resultRows = useMemo(() => {
    if (preview.sampleRows?.length) return preview.sampleRows;
    const grid = preview.gridRows ?? [];
    // First grid row is the header line — skip it for SQL-style data rows.
    return grid.slice(1);
  }, [preview.sampleRows, preview.gridRows]);

  function applySheetHeader(nextSheet: string, nextHeader: number) {
    setSheetName(nextSheet);
    setHeaderRow(nextHeader);
    onSheetOrHeaderChange(nextSheet, nextHeader);
  }

  return (
    <div className="mt-3 space-y-3">
      <div className="flex flex-wrap items-end gap-3">
        <label className="text-xs">
          <span className="text-[10px] uppercase tracking-[0.12em] text-muted">Sheet</span>
          <select
            className="mt-1 block min-w-[10rem] rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
            value={sheetName}
            disabled={busy || !(preview.sheets?.length)}
            onChange={(e) => applySheetHeader(e.target.value, headerRow)}
          >
            {(preview.sheets?.length
              ? preview.sheets
              : [{ name: preview.selectedSheet, index: 0, usedRows: 0, usedCols: 0 }]
            ).map((s) => (
              <option key={`${s.index}-${s.name}`} value={s.name}>
                {s.name}
                {s.usedRows > 0 ? ` (${s.usedRows} rows)` : ""}
              </option>
            ))}
          </select>
        </label>
        <label className="text-xs">
          <span className="text-[10px] uppercase tracking-[0.12em] text-muted">Header row</span>
          <input
            type="number"
            min={1}
            className="mt-1 block w-20 rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
            value={headerRow}
            disabled={busy}
            onChange={(e) => {
              const n = Math.max(1, Number(e.target.value) || 1);
              applySheetHeader(sheetName, n);
            }}
          />
        </label>
        {onRefreshSamples ? (
          <Button variant="secondary" disabled={busy} onClick={onRefreshSamples}>
            Refresh samples
          </Button>
        ) : null}
      </div>

      <SqlResultsGrid
        title={`${preview.selectedSheet}`}
        subtitle={`SELECT TOP ${Math.max(resultRows.length, 1)} * · header row ${preview.headerRow} · ${preview.rowCount.toLocaleString()} data rows in sheet`}
        headers={preview.headers}
        rows={resultRows}
        mappedHeaders={mappedHeaders}
        activeHeader={activeHeader}
        emptyHint="No data rows under this header. Try another sheet or header row."
      />

      {preview.errors?.length ? (
        <ul className="list-disc space-y-1 pl-4 text-xs text-danger">
          {preview.errors.map((e) => (
            <li key={e}>{e}</li>
          ))}
        </ul>
      ) : null}

      <FieldMappingPanel
        title="Excel columns → cashflow"
        description="Pick which sheet header feeds each cashflow field. Mapped columns tint in the results grid."
        mappings={mappings}
        headers={preview.headers}
        editable
        onSourceChange={(targetField, sourceColumn) => {
          setActiveField(targetField);
          const sampleRow = preview.sampleRows?.[0];
          const sample =
            sourceColumn && sampleRow
              ? sampleRow[sourceColumn] ??
                Object.entries(sampleRow).find(
                  ([k]) => k.localeCompare(sourceColumn, undefined, { sensitivity: "accent" }) === 0,
                )?.[1] ??
                null
              : null;
          onMappingsChange(
            mappings.map((m) =>
              m.targetField === targetField
                ? {
                    ...m,
                    sourceColumn: sourceColumn || null,
                    sample: sample && String(sample).trim() ? String(sample) : null,
                    mapped: Boolean(sourceColumn),
                  }
                : m,
            ),
          );
        }}
        emptyHint="Preview a workbook to map columns."
      />
    </div>
  );
}
