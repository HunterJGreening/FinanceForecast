"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { ChevronDown } from "lucide-react";
import { api, DataSourceStatusDto } from "@/lib/api";
import { useOnDatasetCleared } from "@/lib/dataset-events";
import { cn } from "@/lib/utils";

type DatasetChip = {
  id: string;
  kind: string;
  name: string;
  meta?: string;
};

function shortName(name: string, max = 22) {
  if (name.length <= max) return name;
  const ext = name.lastIndexOf(".");
  if (ext > 0 && name.length - ext <= 5) {
    const stem = name.slice(0, ext);
    const suffix = name.slice(ext);
    const keep = Math.max(6, max - suffix.length - 1);
    return `${stem.slice(0, keep)}…${suffix}`;
  }
  return `${name.slice(0, max - 1)}…`;
}

function datasetsFrom(status: DataSourceStatusDto | null): DatasetChip[] {
  if (!status) return [];
  const items: DatasetChip[] = [];

  if (status.csvArFileName || status.csvArCount > 0) {
    items.push({
      id: "ar",
      kind: "AR",
      name: status.csvArFileName ?? "AR dataset",
      meta: `${status.csvArCount.toLocaleString()} rows`,
    });
  }
  if (status.csvApFileName || status.csvApCount > 0) {
    items.push({
      id: "ap",
      kind: "AP",
      name: status.csvApFileName ?? "AP dataset",
      meta: `${status.csvApCount.toLocaleString()} rows`,
    });
  }
  if (
    status.activeSource === "ExcelUpload" ||
    status.excelFileName
  ) {
    items.push({
      id: "excel",
      kind: "Excel",
      name: status.excelFileName ?? status.csvFileName ?? "Workbook",
      meta: status.activeSource === "ExcelUpload" ? "active" : undefined,
    });
  }
  if (status.activeSource === "BusinessCentral" || status.bcConnected) {
    items.push({
      id: "bc",
      kind: "BC",
      name: status.bcCompanyId ? `Company ${status.bcCompanyId}` : "Business Central",
      meta: status.bcConnected ? "connected" : status.bcConfigured ? "configured" : undefined,
    });
  }
  if (status.activeSource === "MockBusinessCentral") {
    items.push({
      id: "demo",
      kind: "Demo",
      name: "Mock Business Central",
    });
  }
  if ((status.bankTransactionCount ?? 0) > 0) {
    items.push({
      id: "bank",
      kind: "Bank",
      name: "Bank transactions",
      meta: `${status.bankTransactionCount!.toLocaleString()} lines`,
    });
  }

  return items;
}

function summaryLabel(datasets: DatasetChip[], status: DataSourceStatusDto | null) {
  if (datasets.length === 0) return { title: "No data yet", tone: "neutral" as const };

  if (datasets.length === 1) {
    const d = datasets[0];
    return {
      title: `${d.kind} · ${shortName(d.name, 18)}`,
      tone: "success" as const,
    };
  }

  // Prefer showing both CSV filenames when that's the main story.
  const ar = datasets.find((d) => d.id === "ar");
  const ap = datasets.find((d) => d.id === "ap");
  if (ar && ap && datasets.every((d) => d.id === "ar" || d.id === "ap" || d.id === "bank")) {
    const bank = datasets.find((d) => d.id === "bank");
    const base = `AR · ${shortName(ar.name, 14)} · AP · ${shortName(ap.name, 14)}`;
    return {
      title: bank ? `${base} · Bank` : base,
      tone: "success" as const,
    };
  }

  const kinds = datasets.map((d) => d.kind);
  const unique = [...new Set(kinds)];
  return {
    title: unique.join(" · "),
    tone:
      status?.activeSource === "BusinessCentral" || status?.bcConnected
        ? ("accent" as const)
        : ("success" as const),
  };
}

export function DataSourceBadge() {
  const pathname = usePathname();
  const [status, setStatus] = useState<DataSourceStatusDto | null>(null);
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);

  const load = useCallback(() => {
    api
      .dataSourceStatus()
      .then(setStatus)
      .catch(() => setStatus(null));
  }, []);

  useEffect(() => {
    load();
    const id = setInterval(load, 5000);
    return () => clearInterval(id);
  }, [load, pathname]);

  useOnDatasetCleared(() => {
    setStatus(null);
    load();
  });

  useEffect(() => {
    setOpen(false);
  }, [pathname]);

  useEffect(() => {
    if (!open) return;
    function onPointer(e: PointerEvent) {
      if (!rootRef.current?.contains(e.target as Node)) setOpen(false);
    }
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") setOpen(false);
    }
    document.addEventListener("pointerdown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onPointer);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  const datasets = datasetsFrom(status);
  const meta = summaryLabel(datasets, status);
  const tones = {
    accent: "bg-accent-soft text-accent border-accent/30",
    success: "bg-[rgba(47,107,79,0.1)] text-success border-[rgba(47,107,79,0.25)]",
    neutral: "bg-surface text-muted border-border",
  };

  return (
    <div className="relative hidden text-right sm:block" ref={rootRef}>
      <p className="text-[10px] uppercase tracking-[0.12em] text-muted">Data source</p>
      <button
        type="button"
        aria-expanded={open}
        aria-haspopup="dialog"
        onClick={() => setOpen((v) => !v)}
        className={cn(
          "mt-0.5 inline-flex max-w-[min(22rem,46vw)] items-center gap-1 rounded border px-2 py-0.5 text-[11px] font-medium transition hover:brightness-[0.98]",
          tones[meta.tone],
        )}
        title="Uploaded datasets"
      >
        <span className="truncate">{meta.title}</span>
        <ChevronDown className={cn("h-3 w-3 shrink-0 opacity-70 transition", open && "rotate-180")} />
      </button>

      {open ? (
        <div
          role="dialog"
          aria-label="Uploaded datasets"
          className="absolute right-0 z-50 mt-1.5 w-[min(20rem,calc(100vw-1.5rem))] overflow-hidden rounded-lg border border-border bg-surface-2 text-left shadow-glow"
        >
          <div className="border-b border-border/70 px-3 py-2">
            <p className="text-xs font-semibold text-foreground">Uploaded datasets</p>
            <p className="text-[10px] text-muted">
              {datasets.length === 0
                ? "Nothing loaded yet"
                : `${datasets.length} source${datasets.length === 1 ? "" : "s"} in the system`}
            </p>
          </div>
          {datasets.length === 0 ? (
            <div className="px-3 py-3 text-xs text-muted">
              Import AR/AP CSV, Excel, or bank extract from Data Sources / Bank Transactions.
            </div>
          ) : (
            <ul className="max-h-64 overflow-auto py-1">
              {datasets.map((d) => (
                <li
                  key={d.id}
                  className="flex items-start gap-2 border-b border-border/40 px-3 py-2 last:border-b-0"
                >
                  <span className="mt-0.5 shrink-0 rounded bg-[rgba(24,40,91,0.08)] px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-[rgba(24,40,91,0.9)]">
                    {d.kind}
                  </span>
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-xs font-medium text-foreground" title={d.name}>
                      {d.name}
                    </p>
                    {d.meta ? <p className="text-[10px] text-muted">{d.meta}</p> : null}
                  </div>
                </li>
              ))}
            </ul>
          )}
          <div className="flex items-center justify-between gap-2 border-t border-border/70 bg-[rgba(24,40,91,0.03)] px-3 py-2">
            <Link
              href="/data-sources"
              className="text-[11px] font-medium text-accent hover:underline"
              onClick={() => setOpen(false)}
            >
              Data Sources
            </Link>
            {(status?.bankTransactionCount ?? 0) > 0 ? (
              <Link
                href="/bank"
                className="text-[11px] font-medium text-accent hover:underline"
                onClick={() => setOpen(false)}
              >
                Bank Transactions
              </Link>
            ) : null}
          </div>
        </div>
      ) : null}
    </div>
  );
}
