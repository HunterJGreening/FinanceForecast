"use client";

import { useEffect, useMemo, useRef, useState, type DragEvent } from "react";
import Link from "next/link";
import { ChevronDown, FileSpreadsheet, Upload } from "lucide-react";
import {
  api,
  BankReconciliationDto,
  BankRuleDto,
  BankTransactionDto,
  CASHFLOW_LINE_KEYS,
  CASHFLOW_LINE_LABELS,
  ColumnConfigColumnDto,
  ImportBankExtractLineRequest,
} from "@/lib/api";
import { suggestBankRules, type RuleSuggestion } from "@/lib/bank-rule-suggestions";

type CategoryOption = { key: string; label: string };
import { cn, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

type ImportResultSummary = {
  sourceLabel: string;
  lineCount: number;
  inflowCount: number;
  outflowCount: number;
  ignoredCount: number;
  defaultedCount: number;
  suggestionCount: number;
  inflowTotal: number;
  outflowTotal: number;
};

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
  { key: "amount", targetField: "Amount", fallback: "Amount" },
  { key: "categoryOverride", targetField: "CategoryOverride", fallback: "Category" },
  { key: "weekNumber", targetField: "WeekNumber", fallback: "Week" },
  { key: "flags", targetField: "Flags", fallback: "Note" },
  { key: "reference", targetField: "Reference", fallback: "Reference" },
  { key: "finalCategory", targetField: "FinalCategory", fallback: "Final category" },
  { key: "ruleRow", targetField: "RuleRow", fallback: "Rule row" },
  { key: "source", targetField: "Source", fallback: "Source" },
  { key: "account", targetField: "Account", fallback: "Account" },
  { key: "currency", targetField: "Currency", fallback: "Currency" },
  { key: "originalAmount", targetField: "OriginalAmount", fallback: "Original amount" },
  { key: "fxRateToAud", targetField: "FxRateToAud", fallback: "FX rate" },
  { key: "extractRow", targetField: "ExtractRow", fallback: "Extract row" },
];

/** Keep the main table short — advanced columns stay in Edit columns. */
const SIMPLE_COL_KEYS = new Set<GridColKey>([
  "date",
  "description",
  "amount",
  "categoryOverride",
  "weekNumber",
  "flags",
]);

type ReviewFilter = "needs" | "in" | "out" | "all";

const RECEIPT_KEYS = new Set(["customer_receipts", "other_receipts"]);
const PAYMENT_KEYS = new Set([
  "vendor_payments",
  "sundry_payments",
  "amex_visa",
  "payroll",
  "payg",
  "super",
  "rent",
  "gst_bas",
  "payroll_tax",
  "interest",
  "loan",
  "other_payments",
]);

/** Map bank type labels to CR (inflow) / DR (outflow). Deposit ≠ Debit. */
function normalizeTransactionIndicator(raw: string): string {
  const s = raw.trim().toUpperCase();
  if (!s) return "";

  if (
    s === "CR" ||
    s === "C" ||
    s === "CREDIT" ||
    s === "DEPOSIT" ||
    s === "DEP" ||
    s === "IN" ||
    s === "INFLOW" ||
    s === "RECEIPT"
  ) {
    return "CR";
  }
  if (
    s === "DR" ||
    s === "D" ||
    s === "DEBIT" ||
    s === "PAYMENT" ||
    s === "PAY" ||
    s === "OUT" ||
    s === "OUTFLOW" ||
    s === "WITHDRAWAL" ||
    s === "WITHDRAW" ||
    s === "WD"
  ) {
    return "DR";
  }

  if (s.includes("DEPOSIT") || s.includes("CREDIT")) return "CR";
  if (s.includes("PAYMENT") || s.includes("DEBIT") || s.includes("WITHDRAW")) return "DR";

  return s;
}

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
          "transtype",
          "transactiontype",
          "transaction type",
          "creditdebit",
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

    let indicator = normalizeTransactionIndicator(get(idx.indicator));
    if (!indicator) {
      indicator = Number(amountRaw) < 0 ? "DR" : "CR";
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

function isIgnore(r: BankTransactionDto) {
  return r.finalCategoryKey === "ignore";
}

function isInflowRow(r: BankTransactionDto) {
  if (isIgnore(r)) return false;
  if (RECEIPT_KEYS.has(r.finalCategoryKey)) return true;
  if (PAYMENT_KEYS.has(r.finalCategoryKey)) return false;
  return r.amount >= 0;
}

export default function BankPage() {
  const [rows, setRows] = useState<BankTransactionDto[]>([]);
  const [rules, setRules] = useState<BankRuleDto[]>([]);
  const [recon, setRecon] = useState<BankReconciliationDto | null>(null);
  const [columnConfig, setColumnConfig] = useState<ColumnConfigColumnDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [paste, setPaste] = useState("");
  const [mode, setMode] = useState<ImportMode>("extract");
  const [busy, setBusy] = useState(false);
  const [dragOver, setDragOver] = useState(false);
  const [showPaste, setShowPaste] = useState(false);
  const [showRules, setShowRules] = useState(false);
  const [reviewFilter, setReviewFilter] = useState<ReviewFilter>("needs");
  const [lastFileName, setLastFileName] = useState<string | null>(null);
  const [importResult, setImportResult] = useState<ImportResultSummary | null>(null);
  const [categoryOptions, setCategoryOptions] = useState<CategoryOption[]>(() =>
    CASHFLOW_LINE_KEYS.map((k) => ({
      key: k,
      label: CASHFLOW_LINE_LABELS[k],
    })),
  );
  const [ruleForm, setRuleForm] = useState({
    keyword: "",
    lineItemKey: "customer_receipts",
  });
  const [suggestionDrafts, setSuggestionDrafts] = useState<Record<string, string>>({});
  const [dismissedSuggestions, setDismissedSuggestions] = useState<Set<string>>(() => new Set());
  const fileRef = useRef<HTMLInputElement>(null);

  const load = () =>
    Promise.all([
      api.listBank(),
      api.listBankRules().catch(() => [] as BankRuleDto[]),
      api.getBankReconciliation().catch(() => null),
      api.getColumnConfig("bank").catch(() => null),
      api.getSetup().catch(() => null),
    ])
      .then(([bank, bankRules, r, cols, setup]) => {
        setRows(bank);
        setRules(bankRules);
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
      if (!SIMPLE_COL_KEYS.has(col.key)) return false;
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

  const baseSuggestions = useMemo(() => suggestBankRules(rows, rules), [rows, rules]);

  const suggestions = useMemo(
    () =>
      baseSuggestions
        .filter((s) => !dismissedSuggestions.has(s.keyword))
        .map((s) => ({
          ...s,
          lineItemKey: suggestionDrafts[s.keyword] ?? s.lineItemKey,
        })),
    [baseSuggestions, dismissedSuggestions, suggestionDrafts],
  );

  const inflowRows = useMemo(() => rows.filter(isInflowRow), [rows]);
  const outflowRows = useMemo(
    () => rows.filter((r) => !isIgnore(r) && !isInflowRow(r)),
    [rows],
  );
  const ignoredRows = useMemo(() => rows.filter(isIgnore), [rows]);
  const needsAttentionRows = useMemo(
    () =>
      rows.filter(
        (r) => !isIgnore(r) && (!r.matchedByRule || /defaulted/i.test(r.flags ?? "")),
      ),
    [rows],
  );

  const filteredRows = useMemo(() => {
    if (reviewFilter === "needs") return needsAttentionRows;
    if (reviewFilter === "in") return inflowRows;
    if (reviewFilter === "out") return outflowRows;
    return rows;
  }, [reviewFilter, needsAttentionRows, inflowRows, outflowRows, rows]);

  const categorySummary = useMemo(() => {
    type Bucket = { key: string; label: string; total: number; count: number };
    const inflowMap = new Map<string, Bucket>();
    const outflowMap = new Map<string, Bucket>();
    let defaultedCount = 0;

    for (const r of rows) {
      if (/defaulted/i.test(r.flags ?? "") || !r.matchedByRule) defaultedCount += 1;
      if (isIgnore(r)) continue;

      const map = isInflowRow(r) ? inflowMap : outflowMap;
      const cur = map.get(r.finalCategoryKey) ?? {
        key: r.finalCategoryKey,
        label: r.finalCategoryLabel,
        total: 0,
        count: 0,
      };
      cur.count += 1;
      cur.total += isInflowRow(r) ? r.amount : Math.abs(r.amount);
      map.set(r.finalCategoryKey, cur);
    }

    const sortBuckets = (a: Bucket, b: Bucket) => b.total - a.total || a.label.localeCompare(b.label);
    const inflow = [...inflowMap.values()].sort(sortBuckets);
    const outflow = [...outflowMap.values()].sort(sortBuckets);
    return {
      inflow,
      outflow,
      inflowTotal: inflow.reduce((s, b) => s + b.total, 0),
      outflowTotal: outflow.reduce((s, b) => s + b.total, 0),
      defaultedCount,
      ignoredCount: ignoredRows.length,
    };
  }, [rows, ignoredRows.length]);

  function summarizeImport(
    bankRows: BankTransactionDto[],
    bankRules: BankRuleDto[],
    sourceLabel: string,
  ): ImportResultSummary {
    const inflow = bankRows.filter(isInflowRow);
    const ignored = bankRows.filter(isIgnore);
    const outflow = bankRows.filter((r) => !isIgnore(r) && !isInflowRow(r));
    const defaultedCount = bankRows.filter(
      (r) => !r.matchedByRule || /defaulted/i.test(r.flags ?? ""),
    ).length;
    const suggestionCount = suggestBankRules(bankRows, bankRules).length;
    return {
      sourceLabel,
      lineCount: bankRows.length,
      inflowCount: inflow.length,
      outflowCount: outflow.length,
      ignoredCount: ignored.length,
      defaultedCount,
      suggestionCount,
      inflowTotal: inflow.reduce((s, r) => s + r.amount, 0),
      outflowTotal: outflow.reduce((s, r) => s + Math.abs(r.amount), 0),
    };
  }

  async function finishImport(sourceLabel: string) {
    const [bank, bankRules] = await Promise.all([
      api.listBank(),
      api.listBankRules().catch(() => [] as BankRuleDto[]),
    ]);
    await load();
    setImportResult(summarizeImport(bank, bankRules, sourceLabel));
  }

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
      await finishImport("Pasted rows");
      setReviewFilter("needs");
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
      const lower = file.name.toLowerCase();
      if (lower.endsWith(".xlsx") || lower.endsWith(".xls")) {
        throw new Error(
          "Excel workbooks aren’t supported on Bank yet — export the Bank Extract sheet as CSV and drop that file.",
        );
      }
      const text = await file.text();
      const lines = parseExtractRows(text, columnConfig);
      if (lines.length === 0) {
        throw new Error(
          "No valid Bank Extract rows in that CSV. Need columns like Date, Description/Narrative, Amount, and Deposit/Payment or CR/DR.",
        );
      }
      await api.importBankExtract(lines);
      setMode("extract");
      setLastFileName(file.name);
      setShowPaste(false);
      await finishImport(file.name);
      setReviewFilter("needs");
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

  async function addRule() {
    const keyword = ruleForm.keyword.trim();
    if (!keyword) return;
    setBusy(true);
    setError(null);
    try {
      await api.upsertBankRule({
        keyword,
        lineItemKey: ruleForm.lineItemKey,
      });
      setRuleForm({ keyword: "", lineItemKey: ruleForm.lineItemKey });
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  async function deleteRule(id: string) {
    if (!confirm("Delete this keyword rule?")) return;
    setBusy(true);
    setError(null);
    try {
      await api.deleteBankRule(id);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  async function acceptSuggestion(s: RuleSuggestion) {
    setBusy(true);
    setError(null);
    try {
      const lineItemKey = suggestionDrafts[s.keyword] ?? s.lineItemKey;
      await api.upsertBankRule({
        keyword: s.keyword,
        lineItemKey,
        note: `Suggested from bank (${s.matchCount} lines)`,
      });
      setDismissedSuggestions((prev) => {
        const next = new Set(prev);
        next.add(s.keyword);
        return next;
      });
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  function dismissSuggestion(keyword: string) {
    setDismissedSuggestions((prev) => {
      const next = new Set(prev);
      next.add(keyword);
      return next;
    });
  }

  function cellClass(key: GridColKey) {
    if (key === "amount" || key === "originalAmount" || key === "fxRateToAud")
      return "p-2 text-right whitespace-nowrap";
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

  function ReviewTable({
    title,
    subtitle,
    data,
    emptyLabel,
  }: {
    title: string;
    subtitle?: string;
    data: BankTransactionDto[];
    emptyLabel: string;
  }) {
    return (
      <Panel className="mb-4 scroll-x-touch p-0">
        <div className="border-b border-border/70 px-3 py-2">
          <p className="text-sm font-semibold">{title}</p>
          {subtitle ? <p className="text-xs text-muted">{subtitle}</p> : null}
        </div>
        <div className="p-2">
          <table className="w-full text-left text-xs">
            <thead>
              <tr className="border-b border-border bg-[rgba(24,40,91,0.92)] text-white">
                {visibleColumns.map((col) => (
                  <th
                    key={col.key}
                    className={cn(
                      "p-2 font-medium",
                      col.key === "amount" ||
                        col.key === "originalAmount" ||
                        col.key === "fxRateToAud"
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
              {data.length === 0 ? (
                <tr>
                  <td colSpan={visibleColumns.length} className="p-6 text-center text-muted">
                    {emptyLabel}
                  </td>
                </tr>
              ) : (
                data.map((r) => (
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
        </div>
      </Panel>
    );
  }

  if (loading) return <LoadingState label="Loading bank…" />;

  const filterTabs: { id: ReviewFilter; label: string; count: number }[] = [
    { id: "needs", label: "Needs category", count: needsAttentionRows.length },
    { id: "in", label: "Money in", count: inflowRows.length },
    { id: "out", label: "Money out", count: outflowRows.length },
    { id: "all", label: "Everything", count: rows.length },
  ];

  return (
    <div className="mx-auto max-w-5xl px-3 py-6">
      <PageHeader
        title="Bank"
        description="Drop your statement CSV. Change the category on any line if it’s wrong."
        actions={
          rows.length > 0 ? (
            <Button
              variant="secondary"
              disabled={busy}
              onClick={async () => {
                if (!confirm("Clear all bank lines?")) return;
                setBusy(true);
                await api.clearBank();
                setLastFileName(null);
                setImportResult(null);
                setDismissedSuggestions(new Set());
                await load();
                setBusy(false);
              }}
            >
              Clear
            </Button>
          ) : null
        }
      />
      {error ? <ErrorState message={error} /> : null}

      <Panel className="mb-4 overflow-hidden p-0">
        <input
          ref={fileRef}
          type="file"
          accept=".csv,text/csv,.txt,.xlsx,.xls"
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
            "flex w-full min-h-[9rem] flex-col items-center justify-center gap-2 px-4 py-8 text-center transition",
            dragOver ? "bg-accent-soft" : "bg-white/70 hover:bg-accent-soft/40",
            busy && "opacity-60",
          )}
        >
          {busy ? (
            <Upload className="h-6 w-6 animate-pulse text-accent" />
          ) : (
            <FileSpreadsheet className="h-6 w-6 text-[rgba(24,40,91,0.75)]" />
          )}
          <p className="text-sm font-semibold">
            {busy ? "Importing…" : "Drop statement CSV here, or click to choose"}
          </p>
          <p className="text-xs text-muted">
            From Excel: save / export the Bank Extract sheet as CSV
          </p>
          {lastFileName ? (
            <p className="text-[11px] text-muted">
              {lastFileName}
              {rows.length ? ` · ${rows.length} lines` : ""}
            </p>
          ) : null}
        </button>

        <div className="border-t border-border/60 px-4 py-2">
          <button
            type="button"
            className="flex w-full items-center justify-between gap-2 py-1 text-left text-xs text-muted hover:text-foreground"
            onClick={() => setShowPaste((v) => !v)}
          >
            <span>Paste rows instead</span>
            <ChevronDown className={cn("h-3.5 w-3.5 transition", showPaste && "rotate-180")} />
          </button>
          {showPaste ? (
            <div className="space-y-2 pb-3 pt-1">
              <textarea
                className="h-24 w-full rounded border border-border bg-surface p-2 text-sm"
                value={paste}
                onChange={(e) => setPaste(e.target.value)}
                placeholder="Date, description, amount, Deposit or Payment…"
              />
              <Button
                disabled={busy || !paste.trim()}
                onClick={() => {
                  setMode("extract");
                  void importPaste();
                }}
              >
                Import pasted lines
              </Button>
            </div>
          ) : null}
        </div>
      </Panel>

      {rows.length === 0 ? (
        <Panel className="p-8 text-center text-sm text-muted">
          No statement loaded yet.
        </Panel>
      ) : (
        <>
          <div className="mb-3 flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
            <span>
              <span className="font-semibold tabular-nums">{rows.length}</span>{" "}
              <span className="text-muted">lines</span>
            </span>
            <span>
              In{" "}
              <span className="font-semibold tabular-nums">
                {formatSignedAud(categorySummary.inflowTotal)}
              </span>
            </span>
            <span>
              Out{" "}
              <span className="font-semibold tabular-nums text-red-800">
                {formatSignedAud(categorySummary.outflowTotal)}
              </span>
            </span>
            {needsAttentionRows.length > 0 ? (
              <span className="text-red-700">
                {needsAttentionRows.length} still need a category
              </span>
            ) : (
              <span className="text-muted">All categorised</span>
            )}
            {recon?.statementClosingBalance != null && recon.difference != null ? (
              <span className={cn(recon.difference !== 0 && "text-red-700")}>
                vs statement {formatSignedAud(recon.difference)}
              </span>
            ) : null}
          </div>

          {suggestions.length > 0 ? (
            <Panel id="bank-rules" className="mb-4 scroll-mt-24 p-4">
              <p className="mb-1 text-sm font-semibold">Quick fixes</p>
              <p className="mb-3 text-xs text-muted">
                Accept a keyword once — it categorises matching lines automatically.
              </p>
              <ul className="space-y-2">
                {suggestions.slice(0, 8).map((s) => (
                  <li
                    key={s.keyword}
                    className="flex flex-wrap items-center gap-2 rounded-md border border-border bg-surface px-3 py-2 text-sm"
                  >
                    <span className="min-w-0 flex-1 font-medium">
                      “{s.keyword}”
                      <span className="ml-2 font-normal text-muted">
                        {s.matchCount} lines · {formatSignedAud(s.totalAbsAmount)}
                      </span>
                    </span>
                    <select
                      className="rounded border border-border px-2 py-1 text-xs"
                      disabled={busy}
                      value={suggestionDrafts[s.keyword] ?? s.lineItemKey}
                      onChange={(e) =>
                        setSuggestionDrafts((d) => ({
                          ...d,
                          [s.keyword]: e.target.value,
                        }))
                      }
                    >
                      {categoryOptions.map((c) => (
                        <option key={c.key} value={c.key}>
                          {c.label}
                        </option>
                      ))}
                      <option value="ignore">Ignore</option>
                    </select>
                    <Button disabled={busy} onClick={() => void acceptSuggestion(s)}>
                      Accept
                    </Button>
                    <Button
                      variant="secondary"
                      disabled={busy}
                      onClick={() => dismissSuggestion(s.keyword)}
                    >
                      Skip
                    </Button>
                  </li>
                ))}
              </ul>
            </Panel>
          ) : null}

          <div id="bank-review" className="mb-2 flex flex-wrap gap-1.5 scroll-mt-24">
            {filterTabs.map((tab) => (
              <button
                key={tab.id}
                type="button"
                onClick={() => setReviewFilter(tab.id)}
                className={cn(
                  "rounded-md border px-2.5 py-1 text-xs transition",
                  reviewFilter === tab.id
                    ? "border-accent bg-accent-soft font-medium text-foreground"
                    : "border-border bg-white text-muted hover:text-foreground",
                )}
              >
                {tab.label}
                <span className="ml-1 tabular-nums opacity-70">{tab.count}</span>
              </button>
            ))}
          </div>

          <ReviewTable
            title={
              reviewFilter === "needs"
                ? "Needs a category"
                : reviewFilter === "in"
                  ? "Money in"
                  : reviewFilter === "out"
                    ? "Money out"
                    : "All lines"
            }
            subtitle={
              reviewFilter === "needs"
                ? "Pick a category on each line, or accept a quick fix above."
                : undefined
            }
            data={filteredRows}
            emptyLabel={
              reviewFilter === "needs"
                ? "Nothing left to categorise."
                : "No lines in this view."
            }
          />

          {ignoredRows.length > 0 && reviewFilter === "all" ? (
            <p className="mb-4 text-xs text-muted">
              Includes {ignoredRows.length} ignored / transfer line(s).
            </p>
          ) : null}

          <div className="mb-2">
            <button
              type="button"
              className="flex items-center gap-1 text-xs text-muted hover:text-foreground"
              onClick={() => setShowRules((v) => !v)}
            >
              <ChevronDown className={cn("h-3.5 w-3.5 transition", showRules && "rotate-180")} />
              Keyword rules ({rules.length})
            </button>
            {showRules ? (
              <Panel className="mt-2 p-3">
                <div className="mb-3 grid gap-2 sm:grid-cols-[1fr_12rem_auto]">
                  <input
                    className="rounded border border-border px-2 py-1.5 text-sm"
                    placeholder="Keyword (e.g. PAYROLL)"
                    value={ruleForm.keyword}
                    onChange={(e) => setRuleForm((f) => ({ ...f, keyword: e.target.value }))}
                  />
                  <select
                    className="rounded border border-border px-2 py-1.5 text-sm"
                    value={ruleForm.lineItemKey}
                    onChange={(e) => setRuleForm((f) => ({ ...f, lineItemKey: e.target.value }))}
                  >
                    {categoryOptions.map((c) => (
                      <option key={c.key} value={c.key}>
                        {c.label}
                      </option>
                    ))}
                    <option value="ignore">Ignore</option>
                  </select>
                  <Button disabled={busy || !ruleForm.keyword.trim()} onClick={() => void addRule()}>
                    Add
                  </Button>
                </div>
                {rules.length === 0 ? (
                  <p className="text-xs text-muted">No saved rules yet.</p>
                ) : (
                  <ul className="max-h-40 space-y-1 overflow-auto text-xs">
                    {rules.map((r) => (
                      <li
                        key={r.id}
                        className="flex items-center justify-between gap-2 border-b border-border/40 py-1"
                      >
                        <span>
                          <span className="font-medium">{r.keyword}</span>
                          <span className="text-muted"> → {r.label}</span>
                        </span>
                        <Button
                          variant="secondary"
                          disabled={busy}
                          onClick={() => void deleteRule(r.id)}
                        >
                          Delete
                        </Button>
                      </li>
                    ))}
                  </ul>
                )}
                <p className="mt-2 text-[11px] text-muted">
                  <Link href="/rules" className="text-accent underline-offset-2 hover:underline">
                    All rules
                  </Link>
                  {" · "}
                  <Link
                    href="/edit-columns"
                    className="text-accent underline-offset-2 hover:underline"
                  >
                    Edit columns
                  </Link>
                </p>
              </Panel>
            ) : null}
          </div>
        </>
      )}

      {importResult ? (
        <Modal
          className="items-end bg-black/35 sm:items-center"
          onBackdropClick={() => setImportResult(null)}
        >
          <div
            className="w-full max-w-sm rounded-t-xl border border-border bg-surface-2 p-5 shadow-panel sm:rounded-lg"
            onClick={(e) => e.stopPropagation()}
          >
            <h2 className="font-display text-xl font-semibold">Loaded {importResult.lineCount} lines</h2>
            <p className="mt-2 text-sm text-muted">
              {importResult.defaultedCount > 0
                ? `${importResult.defaultedCount} still need a category — fix them in the list, or accept a quick fix.`
                : "Everything looks categorised. You’re done."}
            </p>
            <div className="mt-4 flex justify-end">
              <Button
                onClick={() => {
                  setImportResult(null);
                  document
                    .getElementById(
                      importResult.suggestionCount > 0 || importResult.defaultedCount > 0
                        ? "bank-rules"
                        : "bank-review",
                    )
                    ?.scrollIntoView({ behavior: "smooth", block: "start" });
                }}
              >
                OK
              </Button>
            </div>
          </div>
        </Modal>
      ) : null}
    </div>
  );
}
