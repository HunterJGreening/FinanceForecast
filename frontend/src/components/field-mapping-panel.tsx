"use client";

import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import type { FieldMappingDto } from "@/lib/api";

/** ADF-style source column → cashflow field mapping table. */
export function FieldMappingPanel({
  title = "Column → cashflow mapping",
  description,
  mappings,
  emptyHint = "Preview a file to see how columns connect into cashflow.",
  editable = false,
  headers = [],
  activeField = null,
  onActiveFieldChange,
  onSourceChange,
  maxHeightClass = "max-h-56",
}: {
  title?: string;
  description?: string;
  mappings: FieldMappingDto[];
  emptyHint?: string;
  editable?: boolean;
  headers?: string[];
  /** Highlighted target field — used with grid click-to-map. */
  activeField?: string | null;
  onActiveFieldChange?: (targetField: string | null) => void;
  onSourceChange?: (targetField: string, sourceColumn: string | null) => void;
  maxHeightClass?: string;
}) {
  if (!mappings.length) {
    return (
      <div className="mt-3 rounded-md border border-dashed border-border bg-surface-2 px-3 py-2.5 text-xs text-muted">
        {emptyHint}
      </div>
    );
  }

  const missingRequired = mappings.filter((m) => m.required && !m.mapped).length;
  const mappedCount = mappings.filter((m) => m.mapped).length;

  return (
    <div className="mt-3 overflow-hidden rounded-md border border-border">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border bg-surface-2 px-3 py-2">
        <div>
          <p className="text-[10px] uppercase tracking-[0.12em] text-muted">{title}</p>
          {description ? <p className="mt-0.5 text-xs text-muted">{description}</p> : null}
        </div>
        <div className="flex flex-wrap gap-1.5">
          <Badge tone="success">{mappedCount} mapped</Badge>
          {missingRequired > 0 ? (
            <Badge tone="danger">{missingRequired} required missing</Badge>
          ) : (
            <Badge tone="accent">Ready for cashflow</Badge>
          )}
        </div>
      </div>
      <div className={cn("overflow-auto", maxHeightClass)}>
        <table className="w-full min-w-[28rem] border-collapse text-left text-xs">
          <thead className="sticky top-0 bg-surface">
            <tr className="border-b border-border text-[10px] uppercase tracking-[0.1em] text-muted">
              <th className="px-3 py-2 font-medium">Source column</th>
              <th className="px-3 py-2 font-medium">Cashflow field</th>
              <th className="px-3 py-2 font-medium">Used for</th>
              <th className="px-3 py-2 font-medium">Sample</th>
              <th className="px-3 py-2 font-medium">Status</th>
            </tr>
          </thead>
          <tbody>
            {mappings.map((m) => {
              const isActive = activeField === m.targetField;
              return (
                <tr
                  key={m.targetField}
                  className={cn(
                    "border-b border-border/70 last:border-0",
                    isActive && "bg-accent/10",
                    onActiveFieldChange && "cursor-pointer hover:bg-surface-2",
                  )}
                  onClick={() => onActiveFieldChange?.(m.targetField)}
                >
                  <td className="px-3 py-1.5 font-mono text-[11px]">
                    {editable && onSourceChange ? (
                      <select
                        className="w-full max-w-[12rem] rounded border border-border bg-surface px-1.5 py-1 font-mono text-[11px]"
                        value={m.sourceColumn ?? ""}
                        onClick={(e) => e.stopPropagation()}
                        onChange={(e) =>
                          onSourceChange(m.targetField, e.target.value ? e.target.value : null)
                        }
                      >
                        <option value="">—</option>
                        {headers.map((h) => (
                          <option key={h} value={h}>
                            {h}
                          </option>
                        ))}
                        {m.sourceColumn && !headers.includes(m.sourceColumn) ? (
                          <option value={m.sourceColumn}>{m.sourceColumn}</option>
                        ) : null}
                      </select>
                    ) : (
                      (m.sourceColumn ?? <span className="text-muted">—</span>)
                    )}
                  </td>
                  <td className="px-3 py-1.5 font-medium">
                    {m.targetField}
                    {m.required ? <span className="ml-1 text-danger">*</span> : null}
                  </td>
                  <td className="px-3 py-1.5 text-muted">{m.cashflowRole}</td>
                  <td className="max-w-[8rem] truncate px-3 py-1.5 font-mono text-[11px] text-muted">
                    {m.sample ?? "—"}
                  </td>
                  <td className="px-3 py-1.5">
                    {m.mapped ? (
                      <Badge tone="success">Mapped</Badge>
                    ) : m.required ? (
                      <Badge tone="danger">Missing</Badge>
                    ) : (
                      <Badge tone="neutral">Optional</Badge>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
}

/** Apply a source-column change and refresh the sample from the first preview row. */
export function applyMappingSource(
  mappings: FieldMappingDto[],
  targetField: string,
  sourceColumn: string | null,
  sampleRow?: Record<string, string> | null,
): FieldMappingDto[] {
  let sample: string | null = null;
  if (sourceColumn && sampleRow) {
    const direct = sampleRow[sourceColumn];
    if (direct != null && String(direct).trim()) sample = String(direct);
    else {
      const hit = Object.entries(sampleRow).find(
        ([k]) => k.localeCompare(sourceColumn, undefined, { sensitivity: "accent" }) === 0,
      );
      if (hit?.[1] != null && String(hit[1]).trim()) sample = String(hit[1]);
    }
  }
  return mappings.map((m) =>
    m.targetField === targetField
      ? {
          ...m,
          sourceColumn: sourceColumn || null,
          sample,
          mapped: Boolean(sourceColumn),
        }
      : m,
  );
}
