"use client";

import { useEffect, useMemo, useState } from "react";
import {
  api,
  FinanceHistoryWeekDetailDto,
  FinanceHistoryWeekSummaryDto,
  ImportHistoryDetailDto,
  ImportHistorySummaryDto,
} from "@/lib/api";
import { formatAud, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import {
  CartesianGrid,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";

export default function StoragePage() {
  const [rows, setRows] = useState<FinanceHistoryWeekSummaryDto[]>([]);
  const [imports, setImports] = useState<ImportHistorySummaryDto[]>([]);
  const [detail, setDetail] = useState<FinanceHistoryWeekDetailDto | null>(null);
  const [importDetail, setImportDetail] = useState<ImportHistoryDetailDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    Promise.all([api.listFinanceHistory(), api.importHistory()])
      .then(([weeks, history]) => {
        setRows(weeks);
        setImports(history);
      })
      .catch((e) => setError(e instanceof Error ? e.message : String(e)))
      .finally(() => setLoading(false));
  }, []);

  const trend = useMemo(
    () =>
      [...imports]
        .filter((i) => i.netCash != null || i.hasSnapshot)
        .reverse()
        .map((i) => ({
          label: formatDate(i.archivedAt ?? i.completedAt ?? i.startedAt),
          net: i.netCash ?? 0,
          closing: i.closingCash ?? 0,
        })),
    [imports],
  );

  async function openWeek(weekCommencing: string) {
    setBusy(true);
    setError(null);
    setImportDetail(null);
    try {
      setDetail(await api.getFinanceHistoryWeek(weekCommencing.slice(0, 10)));
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  async function openImport(batchId: string) {
    setBusy(true);
    setError(null);
    setDetail(null);
    try {
      setImportDetail(await api.importHistoryDetail(batchId));
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  if (loading) return <LoadingState label="Loading storage…" />;

  return (
    <div className="mx-auto max-w-4xl px-4 py-6">
      <PageHeader
        title="Storage"
        description="Finished calendar weeks plus import history. Re-uploading a CSV archives the prior live forecast so you can see cashflow fluctuate."
      />
      {error ? <ErrorState message={error} /> : null}

      <Panel className="mb-6 p-4">
        <h2 className="font-display text-lg font-semibold">Import cashflow trend</h2>
        <p className="mt-1 text-sm text-muted">
          Net cash from snapshots captured when each dataset was superseded.
        </p>
        {trend.length < 2 ? (
          <p className="mt-4 text-sm text-muted">
            Import a CSV, then import again — the first snapshot appears here after the second upload.
          </p>
        ) : (
          <div className="mt-4 h-56 w-full">
            <ResponsiveContainer width="100%" height="100%">
              <LineChart data={trend}>
                <CartesianGrid strokeDasharray="3 3" stroke="rgba(24,40,91,0.12)" />
                <XAxis dataKey="label" tick={{ fontSize: 11 }} />
                <YAxis tick={{ fontSize: 11 }} tickFormatter={(v) => formatAud(Number(v))} width={72} />
                <Tooltip formatter={(v) => formatAud(Number(v))} />
                <Line type="monotone" dataKey="net" name="Net" stroke="#18285b" strokeWidth={2} dot={false} />
                <Line
                  type="monotone"
                  dataKey="closing"
                  name="Closing"
                  stroke="#c7a65e"
                  strokeWidth={2}
                  dot={false}
                />
              </LineChart>
            </ResponsiveContainer>
          </div>
        )}
      </Panel>

      <h2 className="mb-2 font-display text-lg font-semibold">Import batches</h2>
      {imports.length === 0 ? (
        <EmptyState
          title="No imports yet"
          detail="Upload AR/AP CSVs on Data Sources, or run the demo import."
        />
      ) : (
        <Panel className="mb-8 space-y-2 p-4">
          {imports.map((r) => (
            <div
              key={r.batchId}
              className="flex flex-wrap items-center justify-between gap-3 border-b border-border/50 py-2 last:border-0"
            >
              <div>
                <p className="font-medium">
                  {r.fileName ?? r.source} · {r.status}
                  {r.archivedAt ? " · archived" : " · current/live era"}
                </p>
                <p className="text-sm text-muted">
                  {formatDate(r.startedAt)}
                  {r.netCash != null ? ` · Net ${formatAud(r.netCash)}` : ""}
                  {r.closingCash != null ? ` · Close ${formatAud(r.closingCash)}` : ""}
                  {" · "}AR {r.salesInvoiceCount} · AP {r.purchaseInvoiceCount}
                </p>
              </div>
              <Button variant="secondary" disabled={busy} onClick={() => void openImport(r.batchId)}>
                View
              </Button>
            </div>
          ))}
        </Panel>
      )}

      <h2 className="mb-2 font-display text-lg font-semibold">Rolled-off weeks</h2>
      {rows.length === 0 ? (
        <EmptyState
          title="No archived weeks yet"
          detail="When Week 1 advances past a finished Monday, that week is stored here automatically."
        />
      ) : (
        <Panel className="space-y-2 p-4">
          {rows.map((r) => (
            <div
              key={r.id}
              className="flex flex-wrap items-center justify-between gap-3 border-b border-border/50 py-2 last:border-0"
            >
              <div>
                <p className="font-medium">Week of {formatDate(r.weekCommencing)}</p>
                <p className="text-sm text-muted">
                  Open {formatAud(r.openingCash)} · Close {formatAud(r.closingCash)} · Net{" "}
                  {formatAud(r.netCash)}
                </p>
                <p className="text-xs text-muted">
                  {r.source} · {formatDate(r.closedAt)} · {r.closedBy}
                </p>
              </div>
              <Button
                variant="secondary"
                disabled={busy}
                onClick={() => void openWeek(r.weekCommencing)}
              >
                View
              </Button>
            </div>
          ))}
        </Panel>
      )}

      {importDetail ? (
        <Panel className="mt-6 p-4">
          <div className="mb-3 flex items-start justify-between gap-3">
            <div>
              <h2 className="font-display text-lg font-semibold">
                {importDetail.fileName ?? importDetail.source}
              </h2>
              <p className="text-sm text-muted">
                {formatDate(importDetail.startedAt)}
                {importDetail.archivedAt ? ` · archived ${formatDate(importDetail.archivedAt)}` : ""}
              </p>
              <p className="mt-1 text-sm text-muted">
                Archived AR {importDetail.archivedArCount} · AP {importDetail.archivedApCount}
                {importDetail.netCash != null ? ` · Net ${formatAud(importDetail.netCash)}` : ""}
              </p>
              {importDetail.message ? (
                <p className="mt-1 text-xs text-muted">{importDetail.message}</p>
              ) : null}
            </div>
            <Button variant="ghost" onClick={() => setImportDetail(null)}>
              Close
            </Button>
          </div>
          <ul className="space-y-1.5 text-sm">
            {Object.entries(importDetail.weekTotals)
              .sort(([a], [b]) => a.localeCompare(b, undefined, { numeric: true }))
              .map(([key, amount]) => (
                <li key={key} className="flex justify-between gap-4 border-b border-border/40 py-1">
                  <span className="font-data text-muted">{key}</span>
                  <span className="font-data">{formatAud(amount)}</span>
                </li>
              ))}
            {Object.keys(importDetail.weekTotals).length === 0 ? (
              <li className="text-sm text-muted">No weekly snapshot on this batch yet.</li>
            ) : null}
          </ul>
        </Panel>
      ) : null}

      {detail ? (
        <Panel className="mt-6 p-4">
          <div className="mb-3 flex items-start justify-between gap-3">
            <div>
              <h2 className="font-display text-lg font-semibold">
                {formatDate(detail.weekCommencing)}
              </h2>
              <p className="text-sm text-muted">Read-only permanent record</p>
            </div>
            <Button variant="ghost" onClick={() => setDetail(null)}>
              Close
            </Button>
          </div>
          <ul className="space-y-1.5 text-sm">
            {Object.entries(detail.amounts)
              .sort(([a], [b]) => a.localeCompare(b))
              .map(([key, amount]) => (
                <li key={key} className="flex justify-between gap-4 border-b border-border/40 py-1">
                  <span className="font-data text-muted">{key}</span>
                  <span className="font-data">{formatAud(amount)}</span>
                </li>
              ))}
          </ul>
        </Panel>
      ) : null}
    </div>
  );
}
