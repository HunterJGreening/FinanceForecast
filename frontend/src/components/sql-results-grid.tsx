"use client";

import { cn } from "@/lib/utils";

/** Azure Data Studio / Azure SQL–style query results grid. */
export function SqlResultsGrid({
  title = "Results",
  subtitle,
  headers,
  rows,
  mappedHeaders,
  activeHeader,
  onHeaderClick,
  emptyHint = "No rows to preview.",
  maxHeightClass = "max-h-64",
}: {
  title?: string;
  subtitle?: string;
  headers: string[];
  /** Each row is values aligned to headers (by index) or a header→value map. */
  rows: Array<string[] | Record<string, string>>;
  /** Headers that are mapped into cashflow — tinted like a selected column. */
  mappedHeaders?: Set<string> | string[];
  activeHeader?: string | null;
  /** Click a column header to assign it to the active cashflow field. */
  onHeaderClick?: (header: string) => void;
  emptyHint?: string;
  maxHeightClass?: string;
}) {
  const mapped =
    mappedHeaders instanceof Set
      ? mappedHeaders
      : new Set(mappedHeaders ?? []);

  const normalized = rows.map((row) => {
    if (Array.isArray(row)) {
      return headers.map((_, i) => row[i] ?? "");
    }
    return headers.map((h) => {
      const direct = row[h];
      if (direct != null && String(direct).length) return String(direct);
      const hit = Object.entries(row).find(
        ([k]) => k.localeCompare(h, undefined, { sensitivity: "accent" }) === 0,
      );
      return hit ? String(hit[1] ?? "") : "";
    });
  });

  return (
    <div className="mt-3 overflow-hidden rounded-md border border-[#c8c8c8] bg-white shadow-sm">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[#c8c8c8] bg-[#f3f3f3] px-3 py-1.5">
        <div className="flex min-w-0 items-center gap-2">
          <span className="rounded-sm bg-[#0078d4] px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-white">
            Results
          </span>
          <p className="truncate text-xs font-medium text-[#323130]">{title}</p>
          {subtitle ? <p className="truncate text-[11px] text-[#605e5c]">{subtitle}</p> : null}
        </div>
        <p className="text-[11px] tabular-nums text-[#605e5c]">
          {normalized.length.toLocaleString()} row{normalized.length === 1 ? "" : "s"}
          {headers.length ? ` · ${headers.length} columns` : ""}
        </p>
      </div>

      {!headers.length || !normalized.length ? (
        <p className="px-3 py-6 text-center text-xs text-[#605e5c]">{emptyHint}</p>
      ) : (
        <div className={cn("overflow-auto", maxHeightClass)}>
          <table className="w-full min-w-max border-collapse text-left font-mono text-[12px] leading-tight">
            <thead className="sticky top-0 z-10">
              <tr className="bg-[#f3f3f3]">
                <th className="sticky left-0 z-[1] border-b border-r border-[#c8c8c8] bg-[#f3f3f3] px-2 py-1.5 text-center text-[10px] font-semibold text-[#605e5c]">
                  #
                </th>
                {headers.map((h) => {
                  const isMapped = mapped.has(h);
                  const isActive = activeHeader != null && activeHeader === h;
                  const clickable = Boolean(onHeaderClick);
                  return (
                    <th
                      key={h}
                      title={
                        clickable
                          ? `Click to map “${h || "(blank)"}” into the selected cashflow field`
                          : isMapped
                            ? `Mapped column: ${h}`
                            : h
                      }
                      className={cn(
                        "border-b border-r border-[#c8c8c8] px-2 py-1.5 font-semibold text-[#323130]",
                        isMapped && "bg-[#deecf9] text-[#004578]",
                        isActive && "bg-[#c7e0f4] ring-1 ring-inset ring-[#0078d4]",
                        clickable && "cursor-pointer hover:bg-[#c7e0f4]",
                      )}
                      onClick={clickable ? () => onHeaderClick?.(h) : undefined}
                    >
                      <span className="block max-w-[11rem] truncate">{h || "(blank)"}</span>
                    </th>
                  );
                })}
              </tr>
            </thead>
            <tbody>
              {normalized.map((cells, ri) => (
                <tr
                  key={ri}
                  className={cn(
                    "odd:bg-white even:bg-[#faf9f8]",
                    "hover:bg-[#f0f6fc]",
                  )}
                >
                  <td className="sticky left-0 z-[1] border-b border-r border-[#edebe9] bg-inherit px-2 py-1 text-center text-[10px] text-[#605e5c]">
                    {ri + 1}
                  </td>
                  {cells.map((value, ci) => {
                    const h = headers[ci] ?? "";
                    const isMapped = mapped.has(h);
                    const isActive = activeHeader != null && activeHeader === h;
                    return (
                      <td
                        key={`${ri}-${ci}`}
                        title={value}
                        className={cn(
                          "max-w-[12rem] truncate border-b border-r border-[#edebe9] px-2 py-1 text-[#323130]",
                          isMapped && "bg-[#f3f9fd]",
                          isActive && "bg-[#deecf9]",
                        )}
                      >
                        {value === "" ? (
                          <span className="text-[#a19f9d]">NULL</span>
                        ) : (
                          value
                        )}
                      </td>
                    );
                  })}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <div className="flex items-center justify-between gap-2 border-t border-[#c8c8c8] bg-[#f3f3f3] px-3 py-1 text-[10px] text-[#605e5c]">
        <span>
          {onHeaderClick
            ? "Select a cashflow field below, then click a column header to map it"
            : "Azure SQL–style preview"}
        </span>
        <span className="tabular-nums">
          ({normalized.length} {normalized.length === 1 ? "row" : "rows"} affected)
        </span>
      </div>
    </div>
  );
}
