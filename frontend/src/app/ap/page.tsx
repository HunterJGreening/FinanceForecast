"use client";

import Link from "next/link";
import { Fragment, useEffect, useMemo, useState } from "react";
import {
  api,
  ApOpenItem,
  CASHFLOW_LINE_KEYS,
  CASHFLOW_LINE_LABELS,
} from "@/lib/api";
import { countryChipClass, countryLabel } from "@/lib/country";
import { cn, formatAud, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import { LineageDrawer } from "@/components/lineage-drawer";
import { notifyForecastRun, useOnDatasetCleared } from "@/lib/dataset-events";

type GroupMode = "none" | "supplier" | "country" | "currency" | "lineItem";

function toDateInput(value?: string | null) {
  if (!value) return "";
  return value.slice(0, 10);
}

const PAYMENT_KEYS = CASHFLOW_LINE_KEYS.filter((k) =>
  [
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
  ].includes(k),
);

export default function ApPage() {
  const [items, setItems] = useState<ApOpenItem[]>([]);
  const [selected, setSelected] = useState<ApOpenItem | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [lineage, setLineage] = useState<{ type: string; id: string } | null>(null);
  const [groupMode, setGroupMode] = useState<GroupMode>("supplier");
  const [collapsed, setCollapsed] = useState<Set<string>>(() => new Set());

  const load = () =>
    api
      .listAp()
      .then((data) => {
        setItems(data);
        setSelected((prev) => data.find((x) => x.id === prev?.id) ?? data[0] ?? null);
      })
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));

  useEffect(() => {
    load();
  }, []);

  useOnDatasetCleared(() => {
    setItems([]);
    setSelected(null);
    setLineage(null);
    setError(null);
    load();
  });

  const groups = useMemo(() => {
    if (groupMode === "none") {
      return [{ key: "all", label: "All bills", items }];
    }
    const map = new Map<string, { key: string; label: string; items: ApOpenItem[] }>();
    for (const item of items) {
      let key: string;
      let label: string;
      if (groupMode === "supplier") {
        key = item.vendorExternalId || item.vendorName || "unknown";
        label = item.vendorName || "Unknown supplier";
      } else if (groupMode === "country") {
        key = item.country?.trim().toUpperCase() || "OTHER";
        label = countryLabel(item.country);
      } else if (groupMode === "currency") {
        key = item.currency?.trim().toUpperCase() || "AUD";
        label = key;
      } else {
        key = item.lineItemKey || "vendor_payments";
        label =
          CASHFLOW_LINE_LABELS[key as keyof typeof CASHFLOW_LINE_LABELS] ?? key;
      }
      const g = map.get(key) ?? { key, label, items: [] };
      g.items.push(item);
      map.set(key, g);
    }
    return [...map.values()].sort((a, b) => a.label.localeCompare(b.label));
  }, [items, groupMode]);

  async function saveOverride(patch: {
    payDate?: string | null;
    payStatus?: string;
    lineItemKey?: string;
  }) {
    if (!selected) return;
    setBusy(true);
    setError(null);
    try {
      await api.upsertApOverride({
        invoiceNumber: selected.invoiceNumber,
        ...patch,
      });
      notifyForecastRun();
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Override failed");
    } finally {
      setBusy(false);
    }
  }

  function toggleGroup(key: string) {
    setCollapsed((prev) => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });
  }

  if (loading) return <LoadingState label="Loading AP…" />;

  return (
    <div>
      <PageHeader
        title="AP Review"
        description="Pay/Hold and pay-date overrides rebuild the forecast immediately. Hold rows stay visible."
        actions={
          <Link
            href="/pivot?side=ap"
            className="inline-flex min-h-10 items-center justify-center rounded-md border border-border bg-surface-2 px-3 py-2 text-sm font-medium text-foreground transition hover:border-gold/40 hover:bg-gold-soft sm:min-h-0 sm:py-1.5"
          >
            AP Pivot Table
          </Link>
        }
      />
      {error ? (
        <div className="mb-4">
          <ErrorState message={error} />
        </div>
      ) : null}
      {items.length === 0 ? (
        <Panel>
          <EmptyState title="No AP items" detail="Import AP on Data Sources first." />
        </Panel>
      ) : (
        <div className="grid gap-4 lg:grid-cols-[1.4fr_0.85fr]">
          <Panel className="overflow-hidden p-0">
            <div className="flex flex-wrap items-center gap-2 border-b border-border bg-surface px-3 py-2 text-sm">
              <span className="text-muted">Group by</span>
              {(
                [
                  ["none", "None"],
                  ["supplier", "Supplier"],
                  ["country", "Country"],
                  ["currency", "Currency"],
                  ["lineItem", "Line item"],
                ] as const
              ).map(([id, label]) => (
                <Button
                  key={id}
                  variant={groupMode === id ? "primary" : "secondary"}
                  onClick={() => setGroupMode(id)}
                >
                  {label}
                </Button>
              ))}
            </div>
            <div className="scroll-x-touch">
              <table className="w-full min-w-[1100px] text-left text-xs">
                <thead className="bg-surface text-[10px] uppercase tracking-wide text-muted">
                  <tr>
                    <th className="px-2 py-2">Supplier</th>
                    <th className="px-2 py-2">Bill #</th>
                    <th className="px-2 py-2">Bill Date</th>
                    <th className="px-2 py-2">Due Date</th>
                    <th className="px-2 py-2 text-right">Outstanding</th>
                    <th className="px-2 py-2">CCY</th>
                    <th className="px-2 py-2 text-right">FX</th>
                    <th className="px-2 py-2 text-right">AUD</th>
                    <th className="px-2 py-2">Pay override</th>
                    <th className="px-2 py-2">Pay/Hold</th>
                    <th className="px-2 py-2">Line</th>
                    <th className="px-2 py-2">Cash used</th>
                    <th className="px-2 py-2">Week</th>
                    <th className="px-2 py-2">In forecast</th>
                  </tr>
                </thead>
                <tbody>
                  {groups.map((group) => {
                    const isCollapsed = collapsed.has(group.key);
                    return (
                      <Fragment key={group.key}>
                        {groupMode !== "none" ? (
                          <tr className="border-t border-border bg-surface-2/80">
                            <td colSpan={14} className="px-2 py-1.5">
                              <button
                                type="button"
                                className="flex w-full items-center justify-between gap-2 text-left"
                                onClick={() => toggleGroup(group.key)}
                              >
                                <span className="font-medium">{group.label}</span>
                                <span className="text-muted">
                                  {group.items.length} ·{" "}
                                  {formatAud(
                                    group.items.reduce(
                                      (s, x) => s + (x.outstandingAud ?? x.remainingAmount),
                                      0,
                                    ),
                                  )}{" "}
                                  · {isCollapsed ? "▸" : "▾"}
                                </span>
                              </button>
                            </td>
                          </tr>
                        ) : null}
                        {!isCollapsed
                          ? group.items.map((item) => (
                              <tr
                                key={item.id}
                                className={cn(
                                  "cursor-pointer border-t border-border hover:bg-accent-soft/40",
                                  selected?.id === item.id && "bg-accent-soft/50",
                                  item.payStatus === "Hold" && "opacity-60",
                                )}
                                onClick={() => setSelected(item)}
                              >
                                <td className="px-2 py-2">
                                  <span
                                    className={cn(
                                      "inline-flex max-w-[10rem] truncate rounded px-1.5 py-0.5",
                                      countryChipClass(item.country),
                                    )}
                                    title={countryLabel(item.country)}
                                  >
                                    {item.vendorName || "—"}
                                  </span>
                                </td>
                                <td className="px-2 py-2 font-medium">{item.invoiceNumber}</td>
                                <td className="px-2 py-2 whitespace-nowrap">
                                  {formatDate(item.invoiceDate)}
                                </td>
                                <td className="px-2 py-2 whitespace-nowrap">
                                  {formatDate(item.dueDate)}
                                </td>
                                <td className="px-2 py-2 text-right font-mono">
                                  {formatAud(item.remainingAmount)}
                                </td>
                                <td className="px-2 py-2">{item.currency ?? "AUD"}</td>
                                <td className="px-2 py-2 text-right">
                                  {item.fxRateToAud != null ? item.fxRateToAud.toFixed(4) : "—"}
                                </td>
                                <td className="px-2 py-2 text-right font-mono">
                                  {formatAud(item.outstandingAud ?? item.remainingAmount)}
                                </td>
                                <td className="px-2 py-2 whitespace-nowrap">
                                  {item.payDate ? formatDate(item.payDate) : "—"}
                                </td>
                                <td className="px-2 py-2">{item.payStatus}</td>
                                <td className="px-2 py-2">{item.lineItemKey}</td>
                                <td className="px-2 py-2 whitespace-nowrap">
                                  {formatDate(item.cashDate)}
                                </td>
                                <td className="px-2 py-2">
                                  {item.weekNumber != null ? `W${item.weekNumber}` : "Beyond"}
                                </td>
                                <td className="px-2 py-2">{item.inForecast ? "Yes" : "No"}</td>
                              </tr>
                            ))
                          : null}
                      </Fragment>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </Panel>

          <Panel className="p-5">
            {selected ? (
              <>
                <p className="text-xs uppercase tracking-[0.12em] text-muted">Override cashflow</p>
                <h2 className="mt-1 font-display text-xl font-semibold">{selected.invoiceNumber}</h2>
                <p className="text-sm text-muted">{selected.vendorName || "—"}</p>
                <div className="mt-4 space-y-3 text-sm">
                  <label className="block">
                    <span className="text-muted">Pay date override</span>
                    <input
                      type="date"
                      className="mt-1 w-full rounded border border-border bg-surface px-2 py-1.5"
                      value={toDateInput(selected.payDate)}
                      disabled={busy}
                      onChange={(e) => void saveOverride({ payDate: e.target.value || null })}
                    />
                  </label>
                  <label className="block">
                    <span className="text-muted">Pay / Hold</span>
                    <select
                      className="mt-1 w-full rounded border border-border bg-surface px-2 py-1.5"
                      value={selected.payStatus || "Pay"}
                      disabled={busy}
                      onChange={(e) => void saveOverride({ payStatus: e.target.value })}
                    >
                      <option value="Pay">Pay</option>
                      <option value="Hold">Hold</option>
                    </select>
                  </label>
                  <label className="block">
                    <span className="text-muted">Line item</span>
                    <select
                      className="mt-1 w-full rounded border border-border bg-surface px-2 py-1.5"
                      value={selected.lineItemKey || "vendor_payments"}
                      disabled={busy}
                      onChange={(e) => void saveOverride({ lineItemKey: e.target.value })}
                    >
                      {PAYMENT_KEYS.map((k) => (
                        <option key={k} value={k}>
                          {CASHFLOW_LINE_LABELS[k]}
                        </option>
                      ))}
                    </select>
                  </label>
                  <dl className="space-y-2 border-t border-border pt-3">
                    <div className="flex justify-between gap-2">
                      <dt className="text-muted">Outstanding AUD</dt>
                      <dd>{formatAud(selected.outstandingAud ?? selected.remainingAmount)}</dd>
                    </div>
                    <div className="flex justify-between gap-2">
                      <dt className="text-muted">Cash date used</dt>
                      <dd>{formatDate(selected.cashDate)}</dd>
                    </div>
                    <div className="flex justify-between gap-2">
                      <dt className="text-muted">Week</dt>
                      <dd>
                        {selected.weekNumber != null ? `W${selected.weekNumber}` : "Beyond W13"}
                      </dd>
                    </div>
                    <div className="flex justify-between gap-2">
                      <dt className="text-muted">In forecast</dt>
                      <dd>{selected.inForecast ? "Yes" : "No"}</dd>
                    </div>
                  </dl>
                </div>
                <div className="mt-5">
                  <Button
                    variant="ghost"
                    onClick={() => setLineage({ type: selected.sourceType, id: selected.sourceId })}
                  >
                    Lineage
                  </Button>
                </div>
              </>
            ) : (
              <EmptyState title="Select a bill" />
            )}
          </Panel>
        </div>
      )}
      {lineage ? (
        <LineageDrawer
          entityType={lineage.type}
          entityId={lineage.id}
          onClose={() => setLineage(null)}
        />
      ) : null}
    </div>
  );
}
