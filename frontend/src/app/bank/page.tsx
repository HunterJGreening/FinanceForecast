"use client";

import { useEffect, useMemo, useRef, useState, type DragEvent } from "react";
import Link from "next/link";
import { ChevronDown, FileSpreadsheet, Landmark, Link2, Upload } from "lucide-react";
import {
  api,
  BankReconciliationDto,
  BankTransactionDto,
  CASHFLOW_LINE_KEYS,
  CASHFLOW_LINE_LABELS,
  ColumnConfigColumnDto,
  ImportBankExtractLineRequest,
} from "@/lib/api";

type CategoryOption = { key: string; label: string };
import { cn, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

type ImportMode = "simple" | "extract";

type GridColKey =
  | "date"
  | "description"
  | "amount"
  | "reference"
  | "categoryOverride"
  | "ruleRow"
  | "finalCategory"
  | "weekNumber"
  | "source"
  | "flags"
  | "account"
  | "currency"
  | "originalAmount"
  | "fxRateToAud"
  | "extractRow";

const GRID_COLUMNS: { key: GridColKey; targetField: string; fallback: string }[] = [
  { key: "date", targetField: "Date", fallback: "Date" },
  { key: "description", targetField: "Description", fallback: "Description" },
  { key: "amount", targetField: "Amount", fallback: "Amount (AUD, +in / -out)" },
  { key: "reference", targetField: "Reference", fallback: "Reference" },
  { key: "categoryOverride", targetField: "CategoryOverride", fallback: "Category override" },
  { key: "ruleRow", targetField: "RuleRow", fallback: "Rule row" },
  { key: "finalCategory", targetField: "FinalCategory", fallback: "Final category" },
  { key: "weekNumber", targetField: "WeekNumber", fallback: "Week #" },
  { key: "source", targetField: "Source", fallback: "Source" },
  { key: "flags", targetField: "Flags", fallback: "Flags" },
  { key: "account", targetField: "Account", fallback: "Account" },
  { key: "currency", targetField: "Currency", fallback: "Currency" },
  { key: "originalAmount", targetField: "OriginalAmount", fallback: "Original amount (+in / -out)" },
  { key: "fxRateToAud", targetField: "FxRateToAud", fallback: "FX rate to AUD" },
  { key: "extractRow", targetField: "ExtractRow", fallback: "Extract row" },
];

function formatSignedAud(value: number) {
  const abs = new Intl.NumberFormat("en-AU", {
    style: "currency",
    currency: "AUD",
    maximumFractionDigits: 2,
    minimumFractionDigits: 2,
  }).format(Math.abs(value));
  return value < 0 ? `(${abs})` : abs;
}

function parseCsvLine(line: string): string[] {
  const out: string[] = [];
  let cur = "";
  let inQuotes = false;
  for (let i = 0; i < line.length; i++) {
    const ch = line[i];
    if (ch === '"') {
      if (inQuotes && line[i + 1] === '"') {
        cur += '"';
        i++;
      } else {
        inQuotes = !inQuotes;
      }
      continue;
    }
    if ((ch === "," || ch === "\t") && !inQuotes) {
      out.push(cur.trim());
      cur = "";
      continue;
    }
    cur += ch;
  }
  out.push(cur.trim());
  return out;
}

function normHeader(h: string) {
  return h.trim().toLowerCase().replace(/[\s_]+/g, "");
}

function findColIndex(
  headers: string[],
  columnConfig: ColumnConfigColumnDto[],
  targetFields: string[],
  aliases: string[],
): number {
  for (const tf of targetFields) {
    const cfg = columnConfig.find(
      (c) => c.targetField.toLowerCase() === tf.toLowerCase() || c.id.toLowerCase() === tf.toLowerCase(),
    );
    if (cfg?.sourceHeader) {
      const want = normHeader(cfg.sourceHeader);
      const idx = headers.findIndex((h) => normHeader(h) === want);
      if (idx >= 0) return idx;
    }
  }
  const wants = new Set([...targetFields, ...aliases].map(normHeader));
  return headers.findIndex((h) => wants.has(normHeader(h)));
}

function parseExtractRows(
  text: string,
  columnConfig: ColumnConfigColumnDto[],
): ImportBankExtractLineRequest[] {
  const rawLines = text
    .split(/\r?\n/)
    .map((l) => l.trim())
    .filter(Boolean);
  if (rawLines.length === 0) return [];

  const firstParts = parseCsvLine(rawLines[0]);
  const looksLikeHeader = firstParts.some((p) =>
    /date|narrative|description|amount|cr|dr|debit|credit|account|currency/i.test(p),
  );

  let headers: string[] = [];
  let dataStart = 0;
  if (looksLikeHeader) {
    headers = firstParts;
    dataStart = 1;
  }

  const idx = {
    date: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["Date"], ["date", "transactiondate", "transaction date"])
      : 0,
    narrative: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["Narrative", "Description"], [
          "narrative",
          "description",
          "memo",
          "particulars",
        ])
      : 1,
    amount: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["AbsoluteAmount", "Amount", "OriginalAmount"], [
          "absoluteamount",
          "amount",
          "originalamount",
          "value",
        ])
      : 2,
    indicator: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["TransactionIndicator"], [
          "transactionindicator",
          "cr|dr",
          "crdr",
          "drcr",
          "type",
          "debitcredit",
          "indicator",
        ])
      : 3,
    account: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["Account"], ["account", "accountnumber"])
      : 4,
    currency: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["Currency"], ["currency", "ccy"])
      : 5,
    reference: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["Reference"], ["reference", "bankreference", "ref"])
      : 6,
    category: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["CategoryOverride", "FinalCategory"], [
          "category",
          "categoryoverride",
          "categorykey",
        ])
      : 7,
    fx: looksLikeHeader
      ? findColIndex(headers, columnConfig, ["FxRate", "FxRateToAud"], ["fxrate", "fx", "rate"])
      : 8,
  };

  const lines: ImportBankExtractLineRequest[] = [];
  for (let i = dataStart; i < rawLines.length; i++) {
    const parts = parseCsvLine(rawLines[i]);
    const get = (j: number) => (j >= 0 ? (parts[j] ?? "").trim() : "");
    const transactionDate = get(idx.date);
    const narrative = get(idx.narrative);
    const amountRaw = get(idx.amount).replace(/[^0-9.-]/g, "");
    const absoluteAmount = Math.abs(Number(amountRaw || 0));
    if (!transactionDate || !narrative || !(absoluteAmount > 0)) continue;

    let indicator = get(idx.indicator).toUpperCase();
    if (!indicator) {
      // Signed amount column without CR/DR
      indicator = Number(amountRaw) < 0 ? "DR" : "CR";
    } else if (indicator.startsWith("D") || indicator === "DEBIT") {
      indicator = "DR";
    } else {
      indicator = "CR";
    }

    const fxRaw = get(idx.fx).replace(/[^0-9.]/g, "");
    lines.push({
      transactionDate,
      narrative,
      absoluteAmount,
      transactionIndicator: indicator,
      account: get(idx.account) || undefined,
      currency: get(idx.currency) || undefined,
      bankReference: get(idx.reference) || undefined,
      categoryOverride: get(idx.category) || undefined,
      fxRateOverride: fxRaw ? Number(fxRaw) : null,
    });
  }
  return lines;
}

export default function BankPage() {
  const [rows, setRows] = useState<BankTransactionDto[]>([]);
  const [recon, setRecon] = useState<BankReconciliationDto | null>(null);
  const [columnConfig, setColumnConfig] = useState<ColumnConfigColumnDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [paste, setPaste] = useState("");
  const [mode, setMode] = useState<ImportMode>("extract");
  const [busy, setBusy] = useState(false);
  const [dragOver, setDragOver] = useState(false);
  const [showPaste, setShowPaste] = useState(false);
  const [lastFileName, setLastFileName] = useState<string | null>(null);
  const [categoryOptions, setCategoryOptions] = useState<CategoryOption[]>(() =>
    CASHFLOW_LINE_KEYS.map((k) => ({
      key: k,
      label: CASHFLOW_LINE_LABELS[k],
    })),
  );
  const fileRef = useRef<HTMLInputElement>(null);

  const load = () =>
    Promise.all([
      api.listBank(),
      api.getBankReconciliation().catch(() => null),
      api.getColumnConfig("bank").catch(() => null),
      api.getSetup().catch(() => null),
    ])
      .then(([bank, r, cols, setup]) => {
        setRows(bank);
        setRecon(r);
        if (cols) setColumnConfig(cols.columns);
        if (setup) {
          setCategoryOptions(
            setup.lineItems
              .filter((i) => !i.bankOnly && !i.hidden)
              .map((i) => ({
                key: i.key,
                label: setup.lineItemLabels?.[i.key] || i.defaultLabel,
              })),
          );
        }
      })
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));

  useEffect(() => {
    load();
  }, []);

  const visibleColumns = useMemo(() => {
    return GRID_COLUMNS.filter((col) => {
      const cfg = columnConfig.find(
        (c) =>
          c.targetField.toLowerCase() === col.targetField.toLowerCase() ||
          c.id.toLowerCase() === col.key.toLowerCase(),
      );
      return cfg ? cfg.enabled : true;
    }).map((col) => {
      const cfg = columnConfig.find(
        (c) =>
          c.targetField.toLowerCase() === col.targetField.toLowerCase() ||
          c.id.toLowerCase() === col.key.toLowerCase(),
      );
      return { ...col, label: cfg?.displayName?.trim() || col.fallback };
    });
  }, [columnConfig]);

  async function importPaste() {
    setBusy(true);
    setError(null);
    try {
      const rawLines = paste
        .split(/\r?\n/)
        .map((l) => l.trim())
        .filter(Boolean);

      if (mode === "simple") {
        const lines = rawLines
          .map((line) => {
            const parts = parseCsvLine(line);
            return {
              date: parts[0]?.trim() ?? "",
              description: parts[1]?.trim() ?? "",
              amount: Number(parts[2]?.replace(/[^0-9.-]/g, "") || 0),
              reference: parts[3]?.trim(),
            };
          })
          .filter((l) => l.description && l.date);
        await api.importBank(lines);
      } else {
        const lines = parseExtractRows(paste, columnConfig);
        if (lines.length === 0) throw new Error("No valid Bank Extract rows found.");
        await api.importBankExtract(lines);
      }
      setPaste("");
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  async function importCsvFile(file: File) {
    setBusy(true);
    setError(null);
    try {
      const text = await file.text();
      const lines = parseExtractRows(text, columnConfig);
      if (lines.length === 0) throw new Error("No valid Bank Extract rows in that CSV.");
      await api.importBankExtract(lines);
      setMode("extract");
      setLastFileName(file.name);
      setShowPaste(false);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
      if (fileRef.current) fileRef.current.value = "";
    }
  }

  function onDropFile(e: DragEvent) {
    e.preventDefault();
    setDragOver(false);
    const f = e.dataTransfer.files?.[0];
    if (f) void importCsvFile(f);
  }

  async function setOverride(id: string, key: string | null) {
    setBusy(true);
    try {
      await api.setBankOverride(id, key);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  function cellClass(key: GridColKey) {
    if (key === "amount" || key === "originalAmount" || key === "fxRateToAud") return "p-2 text-right whitespace-nowrap";
    if (key === "date" || key === "weekNumber" || key === "ruleRow" || key === "extractRow")
      return "p-2 whitespace-nowrap";
    return "p-2";
  }

  function renderCell(r: BankTransactionDto, key: GridColKey) {
    switch (key) {
      case "date":
        return formatDate(r.date);
      case "description":
        return r.description;
      case "amount":
        return (
          <span className={r.amount < 0 ? "text-red-700" : undefined}>{formatSignedAud(r.amount)}</span>
        );
      case "reference":
        return r.reference ?? "—";
      case "categoryOverride":
        return (
          <select
            className="max-w-[9rem] rounded border border-border px-1 py-0.5"
            disabled={busy}
            value={r.categoryOverride ?? ""}
            onChange={(e) => setOverride(r.id, e.target.value || null)}
          >
            <option value="">(rule / default)</option>
            {categoryOptions.map((c) => (
              <option key={c.key} value={c.key}>
                {c.label}
              </option>
            ))}
            <option value="ignore">Ignore</option>
          </select>
        );
      case "ruleRow":
        return r.ruleRow ?? "—";
      case "finalCategory":
        return r.finalCategoryLabel;
      case "weekNumber":
        return r.weekNumber ?? "—";
      case "source":
        return r.source ?? "—";
      case "flags":
        return r.flags ? (
          <span
            className={cn(
              "inline-block rounded px-1.5 py-0.5 text-[10px] font-medium",
              /defaulted|before week|after week|no aud/i.test(r.flags)
                ? "bg-red-100 text-red-800"
                : "text-muted",
            )}
          >
            {r.flags}
          </span>
        ) : (
          "—"
        );
      case "account":
        return <span className="text-muted">{r.account ?? "—"}</span>;
      case "currency":
        return r.currency ?? "AUD";
      case "originalAmount":
        return r.originalAmount != null ? (
          <span className={r.originalAmount < 0 ? "text-red-700" : undefined}>
            {formatSignedAud(r.originalAmount)}
          </span>
        ) : (
          "—"
        );
      case "fxRateToAud":
        return r.fxRateToAud != null ? r.fxRateToAud.toFixed(4) : "—";
      case "extractRow":
        return r.extractRow ?? "—";
      default:
        return "—";
    }
  }

  if (loading) return <LoadingState label="Loading bank transactions…" />;

  return (
    <div className="mx-auto max-w-[1600px] px-3 py-6">
      <PageHeader
        title="Bank Transactions"
        description="Drop a bank statement CSV — rules sort each line into cashflow categories below."
        actions={
          <div className="flex flex-wrap gap-2">
            <Link
              href="/edit-columns"
              className="inline-flex items-center rounded border border-border bg-white px-3 py-1.5 text-sm hover:bg-accent-soft"
            >
              Edit columns
            </Link>
            <Button
              variant="secondary"
              disabled={busy}
              onClick={async () => {
                if (!confirm("Clear all bank lines?")) return;
                setBusy(true);
                await api.clearBank();
                setLastFileName(null);
                await load();
                setBusy(false);
              }}
            >
              Clear bank
            </Button>
          </div>
        }
      />
      {error ? <ErrorState message={error} /> : null}

      <Panel className="mb-4 overflow-hidden p-0">
        <div className="border-b border-border/70 bg-[linear-gradient(135deg,rgba(24,40,91,0.08),rgba(24,40,91,0.02))] px-4 py-3">
          <div className="flex flex-wrap items-center gap-3 text-sm">
            <div className="flex items-center gap-2">
              <span className="flex h-7 w-7 items-center justify-center rounded-full bg-[rgba(24,40,91,0.9)] text-[11px] font-semibold text-white">
                1
              </span>
              <span className="font-medium">Bring in statement</span>
            </div>
            <span className="hidden text-muted sm:inline">→</span>
            <div className="flex items-center gap-2 text-muted">
              <span className="flex h-7 w-7 items-center justify-center rounded-full border border-border bg-white text-[11px] font-semibold">
                2
              </span>
              <span>Rules categorise</span>
            </div>
            <span className="hidden text-muted sm:inline">→</span>
            <div className="flex items-center gap-2 text-muted">
              <span className="flex h-7 w-7 items-center justify-center rounded-full border border-border bg-white text-[11px] font-semibold">
                3
              </span>
              <span>Review table below</span>
            </div>
          </div>
        </div>

        <div className="grid gap-3 p-4 lg:grid-cols-[1.4fr_1fr]">
          <input
            ref={fileRef}
            type="file"
            accept=".csv,text/csv,.txt"
            className="hidden"
            onChange={(e) => {
              const f = e.target.files?.[0];
              if (f) void importCsvFile(f);
            }}
          />
          <button
            type="button"
            disabled={busy}
            onClick={() => {
              setMode("extract");
              fileRef.current?.click();
            }}
            onDragEnter={(e) => {
              e.preventDefault();
              setDragOver(true);
            }}
            onDragOver={(e) => {
              e.preventDefault();
              setDragOver(true);
            }}
            onDragLeave={(e) => {
              e.preventDefault();
              setDragOver(false);
            }}
            onDrop={onDropFile}
            className={cn(
              "group flex min-h-[11rem] flex-col items-center justify-center gap-3 rounded-lg border-2 border-dashed px-4 py-8 text-center transition",
              dragOver
                ? "border-accent bg-accent-soft"
                : "border-border/80 bg-white/70 hover:border-accent/50 hover:bg-accent-soft/40",
              busy && "opacity-60",
            )}
          >
            <span
              className={cn(
                "flex h-12 w-12 items-center justify-center rounded-full transition",
                dragOver ? "bg-accent/20 text-[rgba(24,40,91,0.95)]" : "bg-[rgba(24,40,91,0.08)] text-[rgba(24,40,91,0.85)]",
              )}
            >
              {busy ? (
                <Upload className="h-5 w-5 animate-pulse" />
              ) : (
                <FileSpreadsheet className="h-5 w-5" />
              )}
            </span>
            <div>
              <p className="text-sm font-semibold text-foreground">
                {busy ? "Importing…" : "Drop bank CSV here"}
              </p>
              <p className="mt-1 text-xs text-muted">
                or click to choose a file · date, description, amount, CR/DR
              </p>
            </div>
            {lastFileName ? (
              <p className="rounded bg-[rgba(24,40,91,0.06)] px-2 py-1 text-[11px] text-muted">
                Last import: {lastFileName}
                {rows.length ? ` · ${rows.length} lines` : ""}
              </p>
            ) : null}
          </button>

          <div className="flex flex-col gap-3">
            <div className="flex flex-1 flex-col justify-between rounded-lg border border-border/70 bg-white/80 p-4">
              <div className="flex items-start gap-3">
                <span className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[rgba(24,40,91,0.08)] text-[rgba(24,40,91,0.85)]">
                  <Landmark className="h-4 w-4" />
                </span>
                <div>
                  <p className="text-sm font-semibold">Connect bank</p>
                  <p className="mt-1 text-xs text-muted">
                    Pull a live statement feed later — not wired yet.
                  </p>
                </div>
              </div>
              <Button
                variant="secondary"
                className="mt-4 w-full"
                disabled
                title="Bank feed connection coming soon"
              >
                <Link2 className="mr-1.5 h-3.5 w-3.5" />
                Coming soon
              </Button>
            </div>

            {recon ? (
              <div className="rounded-lg border border-border/70 bg-white/80 p-3 text-xs">
                <p className="mb-2 text-[10px] font-semibold uppercase tracking-wide text-muted">
                  Reconciliation
                </p>
                <div className="grid grid-cols-2 gap-2">
                  <div>
                    <p className="text-muted">Opening</p>
                    <p className="font-medium">{formatSignedAud(recon.openingCash)}</p>
                  </div>
                  <div>
                    <p className="text-muted">Net W1–13</p>
                    <p className="font-medium">{formatSignedAud(recon.netBankWeeks1To13)}</p>
                  </div>
                  <div>
                    <p className="text-muted">Closing</p>
                    <p className="font-medium">{formatSignedAud(recon.calculatedClosing)}</p>
                  </div>
                  <div>
                    <p className="text-muted">vs statement</p>
                    <p
                      className={cn(
                        "font-medium",
                        recon.difference != null && recon.difference !== 0 && "text-red-700",
                      )}
                    >
                      {recon.statementClosingBalance == null
                        ? "Set on Setup"
                        : formatSignedAud(recon.difference ?? 0)}
                    </p>
                  </div>
                </div>
                {(recon.defaultedCount > 0 ||
                  recon.outsideWindowCount > 0 ||
                  recon.noAudAmountCount > 0) && (
                  <p className="mt-2 text-red-700">
                    Needs check: {recon.defaultedCount} defaulted · {recon.outsideWindowCount} outside
                    weeks · {recon.noAudAmountCount} no AUD
                  </p>
                )}
              </div>
            ) : null}
          </div>
        </div>

        <div className="border-t border-border/60 px-4 py-2">
          <button
            type="button"
            className="flex w-full items-center justify-between gap-2 py-1 text-left text-xs text-muted hover:text-foreground"
            onClick={() => setShowPaste((v) => !v)}
          >
            <span>Need to paste rows instead? (advanced)</span>
            <ChevronDown className={cn("h-3.5 w-3.5 transition", showPaste && "rotate-180")} />
          </button>
          {showPaste ? (
            <div className="space-y-2 pb-3 pt-1">
              <div className="flex flex-wrap gap-2">
                <Button
                  variant={mode === "extract" ? "primary" : "secondary"}
                  disabled={busy}
                  onClick={() => setMode("extract")}
                >
                  Extract (CR/DR)
                </Button>
                <Button
                  variant={mode === "simple" ? "primary" : "secondary"}
                  disabled={busy}
                  onClick={() => setMode("simple")}
                >
                  Simple AUD
                </Button>
              </div>
              <textarea
                className="h-24 w-full rounded border border-border bg-surface p-2 text-sm"
                value={paste}
                onChange={(e) => setPaste(e.target.value)}
                placeholder={
                  mode === "extract"
                    ? "Date, narrative, amount, CR or DR…"
                    : "Date, description, signed amount…"
                }
              />
              <Button disabled={busy || !paste.trim()} onClick={() => void importPaste()}>
                Import pasted lines
              </Button>
            </div>
          ) : null}
        </div>
      </Panel>

      <Panel className="scroll-x-touch p-2">
        <table className="w-full text-left text-xs">
          <thead>
            <tr className="border-b border-border bg-[rgba(24,40,91,0.92)] text-white">
              {visibleColumns.map((col) => (
                <th
                  key={col.key}
                  className={cn(
                    "p-2 font-medium",
                    col.key === "amount" || col.key === "originalAmount" || col.key === "fxRateToAud"
                      ? "text-right"
                      : "",
                  )}
                >
                  {col.label}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 ? (
              <tr>
                <td colSpan={visibleColumns.length} className="p-6 text-center text-muted">
                  No bank transactions yet. Upload a Bank Extract CSV or paste rows above.
                </td>
              </tr>
            ) : (
              rows.map((r) => (
                <tr key={r.id} className="border-b border-border/50">
                  {visibleColumns.map((col) => (
                    <td key={col.key} className={cellClass(col.key)}>
                      {renderCell(r, col.key)}
                    </td>
                  ))}
                </tr>
              ))
            )}
          </tbody>
        </table>
      </Panel>
    </div>
  );
}
