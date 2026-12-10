"use client";

import { useEffect, useMemo, useState } from "react";
import { api, ForecastFlow, ForecastSetupDto } from "@/lib/api";
import { notifyDatasetCleared, notifyForecastRun } from "@/lib/dataset-events";
import { Button } from "@/components/ui/button";
import { Modal } from "@/components/ui/modal";
import { ErrorState } from "@/components/ui/panel";

type EditableRow = {
  key: string;
  label: string;
  flow: ForecastFlow;
  bankOnly: boolean;
  isCustom: boolean;
  hidden: boolean;
  required: boolean;
};

function slugify(label: string) {
  return label
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "_")
    .replace(/^_+|_+$/g, "")
    .slice(0, 48);
}

export function CategoriesManager({
  open,
  onClose,
}: {
  open: boolean;
  onClose: () => void;
}) {
  const [rows, setRows] = useState<EditableRow[]>([]);
  const [labels, setLabels] = useState<Record<string, string>>({});
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [newLabel, setNewLabel] = useState("");
  const [newFlow, setNewFlow] = useState<ForecastFlow>("Outflow");

  useEffect(() => {
    if (!open) return;
    setLoading(true);
    setError(null);
    api
      .getSetup()
      .then((setup: ForecastSetupDto) => {
        setLabels(setup.lineItemLabels ?? {});
        setRows(
          setup.lineItems
            .filter((i) => !i.bankOnly)
            .map((i) => ({
              key: i.key,
              label: setup.lineItemLabels?.[i.key] || i.defaultLabel,
              flow: i.flow,
              bankOnly: i.bankOnly,
              isCustom: Boolean(i.isCustom),
              hidden: Boolean(i.hidden),
              required:
                Boolean(i.required)
                || i.key === "vendor_payments"
                || i.key === "customer_receipts",
            })),
        );
      })
      .catch((e) => setError(e instanceof Error ? e.message : String(e)))
      .finally(() => setLoading(false));
  }, [open]);

  const visibleCount = useMemo(() => rows.filter((r) => !r.hidden).length, [rows]);

  async function save() {
    setBusy(true);
    setError(null);
    try {
      const nextLabels: Record<string, string> = { ...labels };
      for (const r of rows) {
        if (!r.isCustom && !r.required) nextLabels[r.key] = r.label.trim() || r.key;
        if (r.required) delete nextLabels[r.key];
      }
      const customLineItems = rows
        .filter((r) => r.isCustom)
        .map((r) => ({
          key: r.key,
          label: r.label.trim() || r.key,
          flow: r.flow,
        }));
      const hiddenLineItemKeys = rows
        .filter((r) => r.hidden && !r.isCustom && !r.required)
        .map((r) => r.key);
      // Custom rows that are "removed" are dropped from customLineItems entirely.
      await api.updateSetup({
        lineItemLabels: nextLabels,
        customLineItems,
        hiddenLineItemKeys,
      });
      notifyForecastRun();
      notifyDatasetCleared();
      onClose();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  function addCategory() {
    const label = newLabel.trim();
    if (!label) return;
    let key = slugify(label);
    if (!key) key = `custom_${Date.now().toString(36)}`;
    const existing = new Set(rows.map((r) => r.key));
    let unique = key;
    let n = 2;
    while (existing.has(unique)) {
      unique = `${key}_${n++}`;
    }
    setRows((prev) => [
      ...prev,
      {
        key: unique,
        label,
        flow: newFlow,
        bankOnly: false,
        isCustom: true,
        hidden: false,
        required: false,
      },
    ]);
    setNewLabel("");
  }

  if (!open) return null;

  return (
    <Modal onBackdropClick={onClose}>
      <div
        role="dialog"
        aria-modal="true"
        aria-label="Cashflow categories"
        className="flex max-h-[min(90dvh,40rem)] w-full max-w-xl flex-col overflow-hidden rounded-lg border border-border bg-surface-2 shadow-glow"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="border-b border-border px-4 py-3">
          <h2 className="font-display text-lg font-semibold">Cashflow categories</h2>
          <p className="mt-0.5 text-xs text-muted">
            Rename or hide optional rows, or add your own. Customer receipts and Vendor Payments are
            required and locked. {visibleCount} visible on the grid.
          </p>
        </div>

        <div className="flex-1 space-y-3 overflow-auto px-4 py-3">
          {error ? <ErrorState message={error} /> : null}
          {loading ? (
            <p className="text-sm text-muted">Loading…</p>
          ) : (
            <>
              <ul className="space-y-2">
                {rows.map((r) => (
                  <li
                    key={r.key}
                    className="flex flex-wrap items-center gap-2 rounded border border-border/70 bg-white/80 px-2 py-1.5"
                  >
                    <input
                      className="min-w-[10rem] flex-1 rounded border border-border px-2 py-1 text-sm disabled:bg-surface disabled:text-muted"
                      value={r.label}
                      disabled={r.required || (r.hidden && !r.isCustom)}
                      onChange={(e) =>
                        setRows((prev) =>
                          prev.map((x) => (x.key === r.key ? { ...x, label: e.target.value } : x)),
                        )
                      }
                    />
                    <span className="text-[10px] uppercase tracking-wide text-muted">
                      {r.flow === "Inflow" ? "In" : "Out"}
                      {r.isCustom ? " · custom" : ""}
                      {r.required ? " · required" : ""}
                    </span>
                    {r.required ? (
                      <span className="text-xs text-muted">Locked</span>
                    ) : r.isCustom ? (
                      <Button
                        variant="ghost"
                        disabled={busy}
                        onClick={() => setRows((prev) => prev.filter((x) => x.key !== r.key))}
                      >
                        Remove
                      </Button>
                    ) : (
                      <Button
                        variant="secondary"
                        disabled={busy}
                        onClick={() =>
                          setRows((prev) =>
                            prev.map((x) => (x.key === r.key ? { ...x, hidden: !x.hidden } : x)),
                          )
                        }
                      >
                        {r.hidden ? "Show" : "Hide"}
                      </Button>
                    )}
                  </li>
                ))}
              </ul>

              <div className="rounded border border-dashed border-border/80 bg-white/50 p-3">
                <p className="mb-2 text-xs font-medium">Add category</p>
                <div className="flex flex-wrap gap-2">
                  <input
                    className="min-w-[12rem] flex-1 rounded border border-border px-2 py-1.5 text-sm"
                    placeholder="e.g. Utilities"
                    value={newLabel}
                    onChange={(e) => setNewLabel(e.target.value)}
                    onKeyDown={(e) => {
                      if (e.key === "Enter") {
                        e.preventDefault();
                        addCategory();
                      }
                    }}
                  />
                  <select
                    className="rounded border border-border px-2 py-1.5 text-sm"
                    value={newFlow}
                    onChange={(e) => setNewFlow(e.target.value as ForecastFlow)}
                  >
                    <option value="Outflow">Payment (out)</option>
                    <option value="Inflow">Receipt (in)</option>
                  </select>
                  <Button disabled={!newLabel.trim()} onClick={addCategory}>
                    Add
                  </Button>
                </div>
              </div>
            </>
          )}
        </div>

        <div className="flex justify-end gap-2 border-t border-border px-4 py-3">
          <Button variant="secondary" disabled={busy} onClick={onClose}>
            Cancel
          </Button>
          <Button disabled={busy || loading} onClick={() => void save()}>
            {busy ? "Saving…" : "Save categories"}
          </Button>
        </div>
      </div>
    </Modal>
  );
}
