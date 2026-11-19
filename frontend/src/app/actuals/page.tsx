"use client";

import { useCallback, useEffect, useState } from "react";
import { api, ActualsSheetDto } from "@/lib/api";
import { formatAud, formatDate } from "@/lib/utils";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import { useOnDatasetCleared, useOnForecastRun } from "@/lib/dataset-events";

export default function ActualsPage() {
  const [sheet, setSheet] = useState<ActualsSheetDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(() => {
    setLoading(true);
    setError(null);
    return api
      .getActuals()
      .then(setSheet)
      .catch((e) => {
        setSheet(null);
        setError(e instanceof Error ? e.message : String(e));
      })
      .finally(() => setLoading(false));
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  useOnForecastRun(() => {
    void load();
  });

  useOnDatasetCleared(() => {
    setSheet(null);
    void load();
  });

  if (loading && !sheet) return <LoadingState label="Loading actuals…" />;
  if (!sheet) return <ErrorState message={error ?? "No actuals"} />;

  return (
    <div className="mx-auto max-w-[1400px] px-3 py-6">
      <PageHeader
        title="Actuals"
        description={`Bank totals for closed weeks (last closed = ${sheet.lastClosedWeek}). Refreshes when you Run schedule. Open weeks show memo activity only.`}
      />
      {error ? (
        <div className="mb-3">
          <ErrorState message={error} />
        </div>
      ) : null}
      <Panel className="scroll-x-touch p-2">
        <table className="w-full min-w-[900px] text-left text-xs">
          <thead>
            <tr className="border-b border-border text-muted">
              <th className="p-2">Category</th>
              {sheet.weekCommencingDates.map((d, i) => (
                <th key={d} className="p-2 text-right">
                  W{i + 1}
                  <div>{formatDate(d)}</div>
                  <div>{sheet.weekClosed[i] ? "Closed" : "Open"}</div>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {sheet.rows.map((r) => (
              <tr key={r.categoryKey} className="border-b border-border/50">
                <td className="p-2 font-medium">{r.label}</td>
                {r.weekAmounts.map((a, i) => (
                  <td key={i} className="p-2 text-right">
                    {a == null ? "—" : formatAud(a)}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>
    </div>
  );
}
