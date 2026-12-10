"use client";

import { useEffect, useState } from "react";
import { api, ImportBatch } from "@/lib/api";
import { formatDate } from "@/lib/utils";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import { useOnDatasetCleared } from "@/lib/dataset-events";

export default function ImportsPage() {
  const [batches, setBatches] = useState<ImportBatch[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = () =>
    api
      .listImports()
      .then(setBatches)
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));

  useEffect(() => {
    load();
  }, []);

  useOnDatasetCleared(() => {
    setBatches([]);
    setError(null);
    load();
  });

  async function runImport() {
    setBusy(true);
    setError(null);
    try {
      await api.runImport();
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Import failed");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <PageHeader
        title="Demo import"
        description="Seeded mock Business Central data for demos. For real data, download CSVs from your ERP and upload them on Data Sources."
        actions={
          <Button disabled={busy} onClick={runImport}>
            {busy ? "Importing…" : "Run mock BC import"}
          </Button>
        }
      />
      {error ? <div className="mb-4"><ErrorState message={error} /></div> : null}
      <Panel className="overflow-hidden">
        {loading ? <LoadingState /> : null}
        {!loading && batches.length === 0 ? (
          <EmptyState title="No import batches yet" />
        ) : null}
        {batches.length > 0 ? (
          <table className="w-full text-left text-sm">
            <thead className="bg-surface text-xs uppercase tracking-wide text-muted">
              <tr>
                <th className="px-4 py-3 font-medium">Started</th>
                <th className="px-4 py-3 font-medium">Status</th>
                <th className="px-4 py-3 font-medium">Customers</th>
                <th className="px-4 py-3 font-medium">Sales</th>
                <th className="px-4 py-3 font-medium">Purchases</th>
                <th className="px-4 py-3 font-medium">GL</th>
                <th className="px-4 py-3 font-medium">Message</th>
              </tr>
            </thead>
            <tbody>
              {batches.map((b) => (
                <tr key={b.id} className="border-t border-border">
                  <td className="px-4 py-3">{formatDate(b.startedAt)}</td>
                  <td className="px-4 py-3">
                    <Badge tone={b.status === "Completed" ? "success" : "neutral"}>{b.status}</Badge>
                  </td>
                  <td className="px-4 py-3">{b.customerCount}</td>
                  <td className="px-4 py-3">{b.salesInvoiceCount}</td>
                  <td className="px-4 py-3">{b.purchaseInvoiceCount}</td>
                  <td className="px-4 py-3">{b.glEntryCount}</td>
                  <td className="px-4 py-3 text-muted">{b.message ?? "—"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        ) : null}
      </Panel>
    </div>
  );
}
