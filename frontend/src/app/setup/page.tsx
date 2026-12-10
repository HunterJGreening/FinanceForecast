"use client";

import { useEffect, useState } from "react";
import { api, ForecastSetupDto, FxRateDto } from "@/lib/api";
import { notifyForecastRun } from "@/lib/dataset-events";
import { formatAud } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

export default function SetupPage() {
  const [setup, setSetup] = useState<ForecastSetupDto | null>(null);
  const [rates, setRates] = useState<FxRateDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [form, setForm] = useState({
    businessName: "",
    currency: "AUD",
    week1Commencing: "",
    openingCash: "",
    minimumCashBuffer: "",
    lastClosedWeek: "0",
    arLagDays: "7",
    apLagDays: "45",
    statementClosingBalance: "",
  });
  const [rateForm, setRateForm] = useState({ currency: "USD", rateToAud: "1.5" });

  const load = () =>
    Promise.all([api.getSetup(), api.listFxRates().catch(() => [] as FxRateDto[])])
      .then(([s, fx]) => {
        setSetup(s);
        setRates(fx);
        setForm({
          businessName: s.businessName,
          currency: s.currency,
          week1Commencing: s.week1Commencing.slice(0, 10),
          openingCash: String(s.openingCash),
          minimumCashBuffer: String(s.minimumCashBuffer),
          lastClosedWeek: String(s.lastClosedWeek),
          arLagDays: String(s.arLagDays),
          apLagDays: String(s.apLagDays),
          statementClosingBalance:
            s.statementClosingBalance != null ? String(s.statementClosingBalance) : "",
        });
      })
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));

  useEffect(() => {
    load();
  }, []);

  async function save() {
    setBusy(true);
    setError(null);
    try {
      const s = await api.updateSetup({
        businessName: form.businessName,
        currency: form.currency,
        openingCash: Number(form.openingCash),
        minimumCashBuffer: Number(form.minimumCashBuffer),
        lastClosedWeek: Number(form.lastClosedWeek),
        arLagDays: Number(form.arLagDays),
        apLagDays: Number(form.apLagDays),
        statementClosingBalance: form.statementClosingBalance
          ? Number(form.statementClosingBalance)
          : null,
      });
      setSetup(s);
      notifyForecastRun();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  async function saveRate() {
    setBusy(true);
    try {
      await api.upsertFxRate({
        currency: rateForm.currency,
        rateToAud: Number(rateForm.rateToAud),
        sourceNote: "Manual Setup",
      });
      await api.refreshAllFx();
      await api.runForecast();
      notifyForecastRun();
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  if (loading) return <LoadingState label="Loading setup…" />;
  if (!setup) return <EmptyState title="Setup unavailable" detail={error ?? "Could not load."} />;

  const h = setup.health;

  return (
    <div className="mx-auto max-w-4xl px-4 py-6">
      <PageHeader
        title="Setup"
        description="Opening cash, buffer, AR lag 7 / AP lag 45, FX rates. Week 1 advances automatically each Monday."
        actions={
          <Button disabled={busy} onClick={save}>
            Save setup
          </Button>
        }
      />
      {error ? <ErrorState message={error} /> : null}

      <Panel className="mb-6 space-y-4 p-4">
        <div className="rounded border border-border/70 bg-white/60 px-3 py-2 text-sm">
          <p className="text-xs uppercase tracking-wide text-muted">Week 1 commencing (auto)</p>
          <p className="mt-1 font-data font-medium text-foreground">{form.week1Commencing}</p>
          <p className="mt-1 text-xs text-muted">
            Advances to the current Monday automatically. Finished weeks are archived forever under
            Storage and cannot be removed.
          </p>
        </div>
        <div className="grid gap-3 sm:grid-cols-2">
          {(
            [
              ["businessName", "Business name"],
              ["currency", "Currency"],
              ["openingCash", "Opening cash"],
              ["minimumCashBuffer", "Minimum cash buffer"],
              ["lastClosedWeek", "Last closed week (0–13)"],
              ["arLagDays", "Customers pay days after due (default 7)"],
              ["apLagDays", "Suppliers paid days after due (default 45)"],
              ["statementClosingBalance", "Bank statement closing (recon)"],
            ] as const
          ).map(([key, label]) => (
            <label key={key} className="block text-sm">
              <span className="text-muted">{label}</span>
              <input
                className="mt-1 w-full rounded border border-border bg-surface px-2 py-1.5"
                type="text"
                value={form[key]}
                onChange={(e) => setForm((f) => ({ ...f, [key]: e.target.value }))}
              />
            </label>
          ))}
        </div>
      </Panel>

      <Panel className="mb-6 p-4">
        <h2 className="mb-3 font-display text-lg font-semibold">Checks & key numbers</h2>
        <ul className="grid gap-2 text-sm sm:grid-cols-2">
          <li>Week 1 Monday: {h.week1MondayCheck}</li>
          <li>Active adjustments: {h.activeManualAdjustments}</li>
          <li>Outside window adj: {h.activeAdjustmentsOutsideWindow}</li>
          <li>Locked snapshots: {h.lockedSnapshotWeeks}</li>
          <li>AR reconcile: {h.arReconcileCheck ?? "—"}</li>
          <li>AP reconcile: {h.apReconcileCheck ?? "—"}</li>
          <li>
            Lowest rolling close:{" "}
            {h.lowestRollingClosingCash != null ? formatAud(h.lowestRollingClosingCash) : "—"}
          </li>
          <li>Weeks below buffer: {h.weeksBelowBuffer ?? "—"}</li>
          <li>Bank defaulted: {h.bankDefaultedCount}</li>
          <li>Bank outside weeks: {h.bankOutsideWindowCount}</li>
          <li>Bank possible dupes: {h.bankPossibleDuplicateCount}</li>
          <li>
            Bank recon diff:{" "}
            {h.bankBalanceDifference != null ? formatAud(h.bankBalanceDifference) : "—"}
          </li>
          <li>Opening cash: {formatAud(setup.openingCash)}</li>
          <li>Line items: {setup.lineItems.filter((i) => !i.bankOnly).length} forecast + Ignore</li>
        </ul>
      </Panel>

      <Panel className="mb-6 p-4">
        <h2 className="mb-3 font-display text-lg font-semibold">FX rates (to AUD)</h2>
        <p className="mb-3 text-sm text-muted">
          Used for foreign AR/AP Outstanding AUD and Bank Extract multi-currency. Saving a rate
          refreshes AR and AP FX, then rebuilds the forecast.
        </p>
        <div className="mb-3 flex flex-wrap gap-2">
          <input
            className="w-24 rounded border border-border px-2 py-1.5 text-sm"
            placeholder="CCY"
            value={rateForm.currency}
            onChange={(e) => setRateForm({ ...rateForm, currency: e.target.value.toUpperCase() })}
          />
          <input
            className="w-32 rounded border border-border px-2 py-1.5 text-sm"
            placeholder="Rate to AUD"
            value={rateForm.rateToAud}
            onChange={(e) => setRateForm({ ...rateForm, rateToAud: e.target.value })}
          />
          <Button disabled={busy} onClick={saveRate}>
            Upsert rate
          </Button>
        </div>
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-b border-border text-muted">
              <th className="p-2">Currency</th>
              <th className="p-2 text-right">Rate → AUD</th>
              <th className="p-2">Note</th>
            </tr>
          </thead>
          <tbody>
            {rates.map((r) => (
              <tr key={r.id} className="border-b border-border/50">
                <td className="p-2 font-medium">{r.currency}</td>
                <td className="p-2 text-right">{r.rateToAud}</td>
                <td className="p-2 text-muted">{r.sourceNote ?? "—"}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>

      <Panel className="p-4">
        <h2 className="mb-3 font-display text-lg font-semibold">Line-item catalogue</h2>
        <ul className="grid gap-1 text-sm sm:grid-cols-2">
          {setup.lineItems.map((i) => (
            <li key={i.key}>
              <span className="font-medium">{i.defaultLabel}</span>
              <span className="text-muted"> · {i.key}</span>
              {i.bankOnly ? <span className="text-muted"> (bank only)</span> : null}
            </li>
          ))}
        </ul>
      </Panel>
    </div>
  );
}
