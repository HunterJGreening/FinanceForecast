"use client";

import { useEffect, useState } from "react";
import {
  api,
  BankReconciliationDto,
  BankTransactionDto,
  CASHFLOW_LINE_KEYS,
  CASHFLOW_LINE_LABELS,
} from "@/lib/api";
import { formatAud, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

type ImportMode = "simple" | "extract";

export default function BankPage() {
  const [rows, setRows] = useState<BankTransactionDto[]>([]);
  const [recon, setRecon] = useState<BankReconciliationDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [paste, setPaste] = useState("");
  const [mode, setMode] = useState<ImportMode>("extract");
  const [busy, setBusy] = useState(false);

  const load = () =>
    Promise.all([api.listBank(), api.getBankReconciliation().catch(() => null)])
      .then(([bank, r]) => {
        setRows(bank);
        setRecon(r);
      })
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));

  useEffect(() => {
    load();
  }, []);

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
            const parts = line.split(/[,\t]/);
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
        // Bank Extract: Date, Narrative, AbsoluteAmount, CR|DR [, Account, Currency, Reference, Category, FxOverride]
        const lines = rawLines
          .map((line) => {
            const parts = line.split(/[,\t]/).map((p) => p.trim());
            const absoluteAmount = Number(parts[2]?.replace(/[^0-9.-]/g, "") || 0);
            const indicator = (parts[3] ?? "").toUpperCase();
            const fxRaw = parts[8]?.replace(/[^0-9.]/g, "");
            return {
              transactionDate: parts[0] ?? "",
              narrative: parts[1] ?? "",
              absoluteAmount,
              transactionIndicator: indicator.startsWith("D") ? "DR" : "CR",
              account: parts[4] || undefined,
              currency: parts[5] || undefined,
              bankReference: parts[6] || undefined,
              categoryOverride: parts[7] || undefined,
              fxRateOverride: fxRaw ? Number(fxRaw) : null,
            };
          })
          .filter((l) => l.narrative && l.transactionDate && l.absoluteAmount > 0);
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

  if (loading) return <LoadingState label="Loading bank…" />;

  return (
    <div className="mx-auto max-w-[1400px] px-3 py-6">
      <PageHeader
        title="Bank transactions"
        description="Import Bank Extract (CR/DR × FX → AUD) or simple signed AUD lines. Rules auto-categorise; override beats rules."
        actions={
          <Button
            variant="secondary"
            disabled={busy}
            onClick={async () => {
              if (!confirm("Clear all bank lines?")) return;
              setBusy(true);
              await api.clearBank();
              await load();
              setBusy(false);
            }}
          >
            Clear bank
          </Button>
        }
      />
      {error ? <ErrorState message={error} /> : null}

      {recon ? (
        <Panel className="mb-4 grid gap-2 p-4 text-sm sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <p className="text-muted">Opening cash</p>
            <p className="font-medium">{formatAud(recon.openingCash)}</p>
          </div>
          <div>
            <p className="text-muted">Net bank W1–13</p>
            <p className="font-medium">{formatAud(recon.netBankWeeks1To13)}</p>
          </div>
          <div>
            <p className="text-muted">Calculated closing</p>
            <p className="font-medium">{formatAud(recon.calculatedClosing)}</p>
          </div>
          <div>
            <p className="text-muted">vs statement</p>
            <p className={`font-medium ${recon.difference != null && recon.difference !== 0 ? "text-red-700" : ""}`}>
              {recon.statementClosingBalance == null
                ? "Set statement close on Setup"
                : `${formatAud(recon.difference ?? 0)} diff`}
            </p>
          </div>
          <div className="text-muted sm:col-span-2 lg:col-span-4">
            QA: Defaulted {recon.defaultedCount} · Outside weeks {recon.outsideWindowCount} ·
            Possible dupes {recon.possibleDuplicateCount} · No AUD {recon.noAudAmountCount}
          </div>
        </Panel>
      ) : null}

      <Panel className="mb-4 space-y-2 p-4">
        <div className="flex flex-wrap gap-2 text-sm">
          <Button
            variant={mode === "extract" ? "primary" : "secondary"}
            disabled={busy}
            onClick={() => setMode("extract")}
          >
            Bank Extract
          </Button>
          <Button
            variant={mode === "simple" ? "primary" : "secondary"}
            disabled={busy}
            onClick={() => setMode("simple")}
          >
            Simple AUD
          </Button>
        </div>
        <p className="text-sm text-muted">
          {mode === "extract"
            ? "Paste TSV/CSV: Date, Narrative, AbsoluteAmount, CR|DR [, Account, Currency, Reference, CategoryKey, FxRateOverride]"
            : "Paste: Date, Description, signed Amount (+in / −out) [, Reference]"}
        </p>
        <textarea
          className="h-28 w-full rounded border border-border bg-surface p-2 text-sm"
          value={paste}
          onChange={(e) => setPaste(e.target.value)}
          placeholder={
            mode === "extract"
              ? "2026-11-10,EFT BAYSIDE,24200,CR,OpAcc,AUD"
              : "2026-11-10,EFT BAYSIDE RETAIL,24200"
          }
        />
        <Button disabled={busy || !paste.trim()} onClick={importPaste}>
          Import lines
        </Button>
      </Panel>

      <Panel className="scroll-x-touch p-2">
        <table className="w-full text-left text-xs">
          <thead>
            <tr className="border-b border-border text-muted">
              <th className="p-2">Date</th>
              <th className="p-2">Account</th>
              <th className="p-2">Description</th>
              <th className="p-2">CCY</th>
              <th className="p-2 text-right">Orig</th>
              <th className="p-2 text-right">FX</th>
              <th className="p-2 text-right">AUD</th>
              <th className="p-2">Category</th>
              <th className="p-2">Week</th>
              <th className="p-2">Flags</th>
              <th className="p-2">Override</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.id} className="border-b border-border/50">
                <td className="p-2 whitespace-nowrap">{formatDate(r.date)}</td>
                <td className="p-2 text-muted">{r.account ?? "—"}</td>
                <td className="p-2">{r.description}</td>
                <td className="p-2">{r.currency ?? "AUD"}</td>
                <td className="p-2 text-right">
                  {r.originalAmount != null ? formatAud(r.originalAmount) : "—"}
                </td>
                <td className="p-2 text-right">
                  {r.fxRateToAud != null ? r.fxRateToAud.toFixed(4) : "—"}
                </td>
                <td className="p-2 text-right">{formatAud(r.amount)}</td>
                <td className="p-2">{r.finalCategoryLabel}</td>
                <td className="p-2">{r.weekNumber ?? "—"}</td>
                <td className="p-2 text-muted">{r.flags || "—"}</td>
                <td className="p-2">
                  <select
                    className="rounded border border-border px-1 py-0.5"
                    disabled={busy}
                    value={r.categoryOverride ?? ""}
                    onChange={(e) => setOverride(r.id, e.target.value || null)}
                  >
                    <option value="">(rule / default)</option>
                    {[...CASHFLOW_LINE_KEYS, "ignore"].map((k) => (
                      <option key={k} value={k}>
                        {k === "ignore"
                          ? "Ignore"
                          : CASHFLOW_LINE_LABELS[k as keyof typeof CASHFLOW_LINE_LABELS]}
                      </option>
                    ))}
                  </select>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>
    </div>
  );
}
