"use client";

import { useEffect, useState } from "react";
import {
  api,
  BankRuleDto,
  CASHFLOW_LINE_KEYS,
  CASHFLOW_LINE_LABELS,
  SupplierCurrencyRuleDto,
} from "@/lib/api";
import { Button } from "@/components/ui/button";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

export default function RulesPage() {
  const [rules, setRules] = useState<BankRuleDto[]>([]);
  const [suppliers, setSuppliers] = useState<SupplierCurrencyRuleDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [form, setForm] = useState({ keyword: "", lineItemKey: "customer_receipts", note: "" });
  const [fxForm, setFxForm] = useState({ supplierName: "", currency: "USD", note: "" });
  const [busy, setBusy] = useState(false);

  const load = () =>
    Promise.all([
      api.listBankRules(),
      api.listSupplierCurrencies().catch(() => [] as SupplierCurrencyRuleDto[]),
    ])
      .then(([r, s]) => {
        setRules(r);
        setSuppliers(s);
      })
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));

  useEffect(() => {
    load();
  }, []);

  async function add() {
    setBusy(true);
    try {
      await api.upsertBankRule(form);
      setForm({ keyword: "", lineItemKey: "customer_receipts", note: "" });
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  async function addSupplierFx() {
    setBusy(true);
    try {
      await api.upsertSupplierCurrency(fxForm);
      setFxForm({ supplierName: "", currency: "USD", note: "" });
      await api.refreshApFx();
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  if (loading) return <LoadingState label="Loading rules…" />;

  return (
    <div className="mx-auto max-w-3xl px-4 py-6">
      <PageHeader
        title="Rules"
        description="Keyword → category for Bank; supplier → currency for AP FX (workbook Rules sheet)."
      />
      {error ? <ErrorState message={error} /> : null}

      <Panel className="mb-4 grid gap-2 p-4 sm:grid-cols-3">
        <input
          className="rounded border border-border px-2 py-1.5"
          placeholder="Keyword"
          value={form.keyword}
          onChange={(e) => setForm({ ...form, keyword: e.target.value })}
        />
        <select
          className="rounded border border-border px-2 py-1.5"
          value={form.lineItemKey}
          onChange={(e) => setForm({ ...form, lineItemKey: e.target.value })}
        >
          {[...CASHFLOW_LINE_KEYS, "ignore"].map((k) => (
            <option key={k} value={k}>
              {k === "ignore"
                ? "Ignore"
                : CASHFLOW_LINE_LABELS[k as keyof typeof CASHFLOW_LINE_LABELS]}
            </option>
          ))}
        </select>
        <Button disabled={busy || !form.keyword} onClick={add}>
          Add keyword rule
        </Button>
      </Panel>

      <Panel className="mb-6 scroll-x-touch p-2">
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-b border-border text-muted">
              <th className="p-2">Order</th>
              <th className="p-2">Keyword</th>
              <th className="p-2">Category</th>
              <th className="p-2">Note</th>
              <th className="p-2" />
            </tr>
          </thead>
          <tbody>
            {rules.map((r) => (
              <tr key={r.id} className="border-b border-border/50">
                <td className="p-2">{r.sortOrder}</td>
                <td className="p-2 font-medium">{r.keyword}</td>
                <td className="p-2">{r.label}</td>
                <td className="p-2 text-muted">{r.note ?? "—"}</td>
                <td className="p-2 text-right">
                  <Button
                    variant="ghost"
                    disabled={busy}
                    onClick={async () => {
                      setBusy(true);
                      await api.deleteBankRule(r.id);
                      await load();
                      setBusy(false);
                    }}
                  >
                    Delete
                  </Button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>

      <h2 className="mb-2 font-display text-lg font-semibold">Supplier currencies (AP FX)</h2>
      <Panel className="mb-4 grid gap-2 p-4 sm:grid-cols-3">
        <input
          className="rounded border border-border px-2 py-1.5"
          placeholder="Supplier name"
          value={fxForm.supplierName}
          onChange={(e) => setFxForm({ ...fxForm, supplierName: e.target.value })}
        />
        <input
          className="rounded border border-border px-2 py-1.5"
          placeholder="Currency (USD)"
          value={fxForm.currency}
          onChange={(e) => setFxForm({ ...fxForm, currency: e.target.value.toUpperCase() })}
        />
        <Button disabled={busy || !fxForm.supplierName} onClick={addSupplierFx}>
          Add supplier FX
        </Button>
      </Panel>

      <Panel className="scroll-x-touch p-2">
        <table className="w-full text-left text-sm">
          <thead>
            <tr className="border-b border-border text-muted">
              <th className="p-2">Supplier</th>
              <th className="p-2">Currency</th>
              <th className="p-2">Note</th>
              <th className="p-2" />
            </tr>
          </thead>
          <tbody>
            {suppliers.map((s) => (
              <tr key={s.id} className="border-b border-border/50">
                <td className="p-2 font-medium">{s.supplierName}</td>
                <td className="p-2">{s.currency}</td>
                <td className="p-2 text-muted">{s.note ?? "—"}</td>
                <td className="p-2 text-right">
                  <Button
                    variant="ghost"
                    disabled={busy}
                    onClick={async () => {
                      setBusy(true);
                      await api.deleteSupplierCurrency(s.id);
                      await load();
                      setBusy(false);
                    }}
                  >
                    Delete
                  </Button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>
    </div>
  );
}
