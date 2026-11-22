"use client";

import Link from "next/link";
import { Fragment, useEffect, useMemo, useState } from "react";
import { usePathname, useRouter, useSearchParams } from "next/navigation";

import {
  api,
  ArOpenItem,
  CASHFLOW_LINE_KEYS,
  CASHFLOW_LINE_LABELS,
} from "@/lib/api";
import { countryLabel } from "@/lib/country";
import { cn, formatAud, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import { LineageDrawer } from "@/components/lineage-drawer";
import { notifyForecastRun, useOnDatasetCleared } from "@/lib/dataset-events";

type GroupMode = "none" | "customer" | "country" | "currency" | "lineItem";
type CategoryOption = { key: string; label: string };

function toDateInput(value?: string | null) {
  if (!value) return "";
  return value.slice(0, 10);
}

const DEFAULT_RECEIPT_OPTIONS: CategoryOption[] = CASHFLOW_LINE_KEYS.filter((k) =>
  ["customer_receipts", "other_receipts"].includes(k),
).map((k) => ({ key: k, label: CASHFLOW_LINE_LABELS[k] }));

export default function ArPage() {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const focusInvoice = searchParams.get("invoice")?.trim() ?? "";
  const [items, setItems] = useState<ArOpenItem[]>([]);
  const [selected, setSelected] = useState<ArOpenItem | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [lineage, setLineage] = useState<{ type: string; id: string } | null>(null);
  const [groupMode, setGroupMode] = useState<GroupMode>("customer");
  const [collapsed, setCollapsed] = useState<Set<string>>(() => new Set());
  const [search, setSearch] = useState("");
  const [receiptOptions, setReceiptOptions] =
    useState<CategoryOption[]>(DEFAULT_RECEIPT_OPTIONS);
  const [draft, setDraft] = useState({
    expectedReceiptDate: "",
    includeStatus: "Include",
    lineItemKey: "customer_receipts",
  });
  const [updateMessage, setUpdateMessage] = useState<string | null>(null);

  function draftFromItem(item: ArOpenItem) {
    return {
      expectedReceiptDate: toDateInput(item.expectedReceiptDate),
      includeStatus: item.includeStatus || "Include",
      lineItemKey: item.lineItemKey || "customer_receipts",
    };
  }

  function clearInvoiceFocusFromUrl() {
    if (!focusInvoice) return;
    router.replace(pathname, { scroll: false });
  }

  function clearSelection() {
    setSelected(null);
    setUpdateMessage(null);
    clearInvoiceFocusFromUrl();
  }

  function selectRow(item: ArOpenItem) {
    if (selected?.id === item.id) {
      clearSelection();
      return;
    }
    setSelected(item);
    setUpdateMessage(null);
    if (
      focusInvoice &&
      item.invoiceNumber.toLowerCase() !== focusInvoice.toLowerCase()
    ) {
      clearInvoiceFocusFromUrl();
    }
  }

  const load = () =>
    Promise.all([api.listAr(), api.getSetup().catch(() => null)])
      .then(([data, setup]) => {
        setItems(data);
        if (setup?.lineItems?.length) {
          setReceiptOptions(
            setup.lineItems
              .filter((i) => !i.bankOnly && !i.hidden && i.flow === "Inflow")
              .map((i) => ({
                key: i.key,
                label: setup.lineItemLabels?.[i.key] || i.defaultLabel,
              })),
          );
        }
        const focused = focusInvoice
          ? data.find((x) => x.invoiceNumber.toLowerCase() === focusInvoice.toLowerCase())
          : null;
        setSelected((prev) => {
          if (focused) return focused;
          if (prev && data.some((x) => x.id === prev.id)) {
            return data.find((x) => x.id === prev.id) ?? prev;
          }
          // Don't auto-pick a row when arriving from cashflow focus that didn't match.
          return focusInvoice ? null : (data[0] ?? null);
        });
      })
      .catch((e) => setError(e instanceof Error ? e.message : String(e)))
      .finally(() => setLoading(false));

  // Keep draft in sync with the selected invoice after loads / row picks.
  useEffect(() => {
    if (!selected) return;
    setDraft(draftFromItem(selected));
  }, [selected?.id, selected?.expectedReceiptDate, selected?.includeStatus, selected?.lineItemKey]);

  useEffect(() => {
    load();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [focusInvoice]);

  useOnDatasetCleared(() => {
    setItems([]);
    setSelected(null);
    setUpdateMessage(null);
    setLineage(null);
    setError(null);
    load();
  });

  const labelFor = (key: string) =>
    receiptOptions.find((o) => o.key === key)?.label ??
    CASHFLOW_LINE_LABELS[key as keyof typeof CASHFLOW_LINE_LABELS] ??
    key;

  const filteredItems = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return items;
    return items.filter((item) => {
      const lineLabel = labelFor(item.lineItemKey);
      const haystack = [
        item.invoiceNumber,
        item.customerName,
        item.customerExternalId,
        item.country,
        countryLabel(item.country),
        item.currency,
        item.lineItemKey,
        lineLabel,
        item.includeStatus,
        item.weekNumber != null ? `w${item.weekNumber}` : "",
        item.weekNumber != null ? String(item.weekNumber) : "",
      ]
        .filter(Boolean)
        .join(" ")
        .toLowerCase();
      return haystack.includes(q);
    });
  }, [items, search]);

  const groups = useMemo(() => {
    if (groupMode === "none") {
      return [{ key: "all", label: "All invoices", items: filteredItems }];
    }
    const map = new Map<string, { key: string; label: string; items: ArOpenItem[] }>();
    for (const item of filteredItems) {
      let key: string;
      let label: string;
      if (groupMode === "customer") {
        key = item.customerExternalId || item.customerName || "unknown";
        label = item.customerName || "Unknown customer";
      } else if (groupMode === "country") {
        key = item.country?.trim().toUpperCase() || "OTHER";
        label = countryLabel(item.country);
      } else if (groupMode === "currency") {
        key = item.currency?.trim().toUpperCase() || "AUD";
        label = key;
      } else {
        key = item.lineItemKey || "customer_receipts";
        label = labelFor(key);
      }
      const g = map.get(key) ?? { key, label, items: [] };
      g.items.push(item);
      map.set(key, g);
    }
    return [...map.values()].sort((a, b) => a.label.localeCompare(b.label));
  }, [filteredItems, groupMode]);

  const focusKey = focusInvoice.toLowerCase();

  // Keep the focused invoice's group open and scroll the row into view.
  useEffect(() => {
    if (!focusKey || items.length === 0) return;
    const focused = items.find((x) => x.invoiceNumber.toLowerCase() === focusKey);
    if (!focused) return;

    const group = groups.find((g) =>
      g.items.some((x) => x.invoiceNumber.toLowerCase() === focusKey),
    );
    if (group) {
      setCollapsed((prev) => {
        if (!prev.has(group.key)) return prev;
        const next = new Set(prev);
        next.delete(group.key);
        return next;
      });
    }

    const id = window.setTimeout(() => {
      document
        .getElementById(`ar-invoice-${focused.id}`)
        ?.scrollIntoView({ behavior: "smooth", block: "center" });
    }, 80);
    return () => window.clearTimeout(id);
  }, [focusKey, items, groups]);

  const draftDirty =
    !!selected &&
    (draft.expectedReceiptDate !== toDateInput(selected.expectedReceiptDate) ||
      draft.includeStatus !== (selected.includeStatus || "Include") ||
      draft.lineItemKey !== (selected.lineItemKey || "customer_receipts"));

  async function updateOverride() {
    if (!selected) return;
    setBusy(true);
    setError(null);
    setUpdateMessage(null);
    try {
      await api.upsertArOverride({
        invoiceNumber: selected.invoiceNumber,
        expectedReceiptDate: draft.expectedReceiptDate || null,
        includeStatus: draft.includeStatus,
        lineItemKey: draft.lineItemKey,
      });
      notifyForecastRun();
      const data = await api.listAr();
      setItems(data);
      const refreshed =
        data.find((x) => x.id === selected.id) ??
        data.find(
          (x) => x.invoiceNumber.toLowerCase() === selected.invoiceNumber.toLowerCase(),
        ) ??
        null;
      setSelected(refreshed);
      const weekLabel =
        refreshed?.weekNumber != null ? `W${refreshed.weekNumber}` : "Beyond W13";
      setUpdateMessage(
        `Override saved — cash ${formatDate(refreshed?.cashDate)} · ${weekLabel} · forecast rebuilt.`,
      );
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

  if (loading) return <LoadingState label="Loading AR…" />;

  return (
    <div>
      <PageHeader
        title="AR Review"
        description="Edit cash date / Include / line item, then click Update override. Excluded rows stay visible."
        actions={
          <Link
            href="/pivot?side=ar"
            className="inline-flex min-h-10 items-center justify-center rounded-md border border-border bg-surface-2 px-3 py-2 text-sm font-medium text-foreground transition hover:border-gold/40 hover:bg-gold-soft sm:min-h-0 sm:py-1.5"
          >
            AR Pivot Table
          </Link>
        }
      />
      {focusInvoice ? (
        <Panel className="mb-3 border-accent/40 bg-accent-soft/40 px-3 py-2 text-sm">
          Opened from cashflow · focused invoice <span className="font-medium">{focusInvoice}</span>
          {selected?.customerName ? (
            <span className="text-muted"> · {selected.customerName}</span>
          ) : null}
        </Panel>
      ) : null}
      {error ? (
        <div className="mb-4">
          <ErrorState message={error} />
        </div>
      ) : null}
      {items.length === 0 ? (
        <Panel>
          <EmptyState title="No AR items" detail="Import AR on Data Sources first." />
        </Panel>
      ) : (
        <div className="grid gap-4 lg:grid-cols-[1.4fr_0.85fr]">
          <Panel className="overflow-hidden p-0">
            <div className="flex flex-wrap items-center gap-2 border-b border-border bg-surface px-3 py-2 text-sm">
              <label className="relative min-w-[12rem] flex-1 sm:max-w-xs">
                <span className="sr-only">Search AR table</span>
                <input
                  type="search"
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  placeholder="Search customer, invoice, country…"
                  className="w-full rounded-md border border-border bg-surface-2 px-2.5 py-1.5 text-sm outline-none placeholder:text-muted focus:border-accent"
                />
              </label>
              {search.trim() ? (
                <span className="text-xs text-muted">
                  {filteredItems.length} of {items.length}
                </span>
              ) : null}
              <span className="text-muted sm:ml-1">Group by</span>
              {(
                [
                  ["none", "None"],
                  ["customer", "Customer"],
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
            <div className="scroll-x-touch" onClick={clearSelection}>
              <table className="w-full min-w-[1100px] text-left text-xs">
                <thead className="bg-surface text-[10px] uppercase tracking-wide text-muted">
                  <tr>
                    <th className="px-2 py-2">Customer</th>
                    <th className="px-2 py-2">Invoice #</th>
                    <th className="px-2 py-2">Invoice Date</th>
                    <th className="px-2 py-2">Due Date</th>
                    <th className="px-2 py-2 text-right">Outstanding</th>
                    <th className="px-2 py-2">CCY</th>
                    <th className="px-2 py-2 text-right">FX</th>
                    <th className="px-2 py-2 text-right">AUD</th>
                    <th className="px-2 py-2">Cash override</th>
                    <th className="px-2 py-2">Include</th>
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
                                onClick={(e) => {
                                  e.stopPropagation();
                                  toggleGroup(group.key);
                                }}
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
                          ? group.items.map((item) => {
                              const isFocus =
                                !!focusKey &&
                                item.invoiceNumber.toLowerCase() === focusKey;
                              return (
                              <tr
                                key={item.id}
                                id={`ar-invoice-${item.id}`}
                                className={cn(
                                  "cursor-pointer border-t border-border hover:bg-accent-soft/40",
                                  selected?.id === item.id && "bg-accent-soft/50",
                                  isFocus &&
                                    "bg-accent-soft ring-2 ring-inset ring-accent shadow-[inset_3px_0_0_0_var(--accent)]",
                                  item.includeStatus === "Exclude" && "opacity-60",
                                )}
                                onClick={(e) => {
                                  e.stopPropagation();
                                  selectRow(item);
                                }}
                              >
                                <td className="max-w-[12rem] truncate px-2 py-2" title={item.customerName || undefined}>
                                  {item.customerName || "—"}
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
                                  {item.expectedReceiptDate
                                    ? formatDate(item.expectedReceiptDate)
                                    : "—"}
                                </td>
                                <td className="px-2 py-2">{item.includeStatus}</td>
                                <td className="px-2 py-2">{item.lineItemKey}</td>
                                <td className="px-2 py-2 whitespace-nowrap">
                                  {formatDate(item.cashDate)}
                                </td>
                                <td className="px-2 py-2">
                                  {item.weekNumber != null ? `W${item.weekNumber}` : "Beyond"}
                                </td>
                                <td className="px-2 py-2">{item.inForecast ? "Yes" : "No"}</td>
                              </tr>
                              );
                            })
                          : null}
                      </Fragment>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </Panel>

          <Panel className="self-start p-5 lg:sticky lg:top-4">
            {selected ? (
              <>
                <p className="text-xs uppercase tracking-[0.12em] text-muted">Override cashflow</p>
                <h2 className="mt-1 font-display text-xl font-semibold">{selected.invoiceNumber}</h2>
                <p className="text-sm text-muted">{selected.customerName || "—"}</p>

                <dl className="mt-4 space-y-2 border-b border-border pb-3 text-sm">
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Customer ID</dt>
                    <dd className="truncate text-right">{selected.customerExternalId || "—"}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Country</dt>
                    <dd>{countryLabel(selected.country)}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Invoice date</dt>
                    <dd>{formatDate(selected.invoiceDate)}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Due date</dt>
                    <dd>{formatDate(selected.dueDate)}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Invoice amount</dt>
                    <dd className="font-mono">{formatAud(selected.amount)}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Outstanding</dt>
                    <dd className="font-mono">{formatAud(selected.remainingAmount)}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Currency</dt>
                    <dd>{selected.currency ?? "AUD"}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">FX → AUD</dt>
                    <dd>
                      {selected.fxRateToAud != null ? selected.fxRateToAud.toFixed(4) : "—"}
                      {selected.fxStatus ? ` · ${selected.fxStatus}` : ""}
                    </dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Outstanding AUD</dt>
                    <dd className="font-mono">
                      {formatAud(selected.outstandingAud ?? selected.remainingAmount)}
                    </dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Days outstanding</dt>
                    <dd>{selected.daysOutstanding}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Days until due</dt>
                    <dd>{selected.daysUntilDue}</dd>
                  </div>
                  <div className="flex justify-between gap-3">
                    <dt className="text-muted">Review</dt>
                    <dd>{selected.reviewStatus}</dd>
                  </div>
                </dl>

                <div className="mt-4 space-y-3 text-sm">
                  <label className="block">
                    <span className="text-muted">Cash date override</span>
                    <input
                      type="date"
                      className="mt-1 w-full rounded border border-border bg-surface px-2 py-1.5"
                      value={draft.expectedReceiptDate}
                      disabled={busy}
                      onChange={(e) =>
                        setDraft((d) => ({ ...d, expectedReceiptDate: e.target.value }))
                      }
                    />
                  </label>
                  <label className="block">
                    <span className="text-muted">Include / Exclude</span>
                    <select
                      className="mt-1 w-full rounded border border-border bg-surface px-2 py-1.5"
                      value={draft.includeStatus}
                      disabled={busy}
                      onChange={(e) =>
                        setDraft((d) => ({ ...d, includeStatus: e.target.value }))
                      }
                    >
                      <option value="Include">Include</option>
                      <option value="Exclude">Exclude</option>
                    </select>
                  </label>
                  <label className="block">
                    <span className="text-muted">Line item</span>
                    <select
                      className="mt-1 w-full rounded border border-border bg-surface px-2 py-1.5"
                      value={draft.lineItemKey}
                      disabled={busy}
                      onChange={(e) =>
                        setDraft((d) => ({ ...d, lineItemKey: e.target.value }))
                      }
                    >
                      {receiptOptions.map((opt) => (
                        <option key={opt.key} value={opt.key}>
                          {opt.label}
                        </option>
                      ))}
                    </select>
                  </label>
                  <dl className="space-y-2 border-t border-border pt-3">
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
                {updateMessage ? (
                  <p className="mt-3 text-sm text-emerald-700">{updateMessage}</p>
                ) : null}
                <div className="mt-5 flex flex-wrap items-center gap-2">
                  <Button disabled={busy || !draftDirty} onClick={() => void updateOverride()}>
                    Update override
                  </Button>
                  {draftDirty ? (
                    <Button
                      variant="secondary"
                      disabled={busy}
                      onClick={() => setDraft(draftFromItem(selected))}
                    >
                      Reset
                    </Button>
                  ) : null}
                  <Button
                    variant="ghost"
                    onClick={() => setLineage({ type: selected.sourceType, id: selected.sourceId })}
                  >
                    Lineage
                  </Button>
                </div>
              </>
            ) : (
              <EmptyState title="Select an invoice" />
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
