"use client";

import { useCallback, useEffect, useState } from "react";
import { api, VarianceSheetDto } from "@/lib/api";
import { formatAud, formatDate } from "@/lib/utils";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import { useOnDatasetCleared, useOnForecastRun } from "@/lib/dataset-events";

function formatPct(v: number | null | undefined) {
  if (v == null) return "—";
  return `${(v * 100).toFixed(1)}%`;
}

export default function VariancePage() {
  const [sheet, setSheet] = useState<VarianceSheetDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(() => {
    setLoading(true);
    setError(null);
    return api
      .getVariance()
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

  if (loading && !sheet) return <LoadingState label="Loading variance…" />;
  if (!sheet) return <ErrorState message={error ?? "No variance"} />;

  const pct = sheet.netVariancePctOfForecast ?? [];

  return (
    <div className="mx-auto max-w-[1400px] px-3 py-6">
      <PageHeader
        title="Variance"
        description="Actual vs locked snapshot (or live Forecast C). Receipts: actual−forecast; payments: forecast−actual. Positive = favourable. % = net variance / |forecast net|."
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
              <th className="p-2">Line</th>
              {sheet.weekCommencingDates.map((d, i) => (
                <th key={d} className="p-2 text-right">
                  W{i + 1}
                  <div>{formatDate(d)}</div>
                  <div className={sheet.forecastBasis[i] === "Locked" ? "text-accent" : ""}>
                    {sheet.forecastBasis[i]}
                  </div>
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {sheet.rows.map((r) => (
              <tr key={r.categoryKey} className="border-b border-border/50">
                <td className="p-2 font-medium">{r.label}</td>
                {r.weekAmounts.map((a, i) => (
                  <td
                    key={i}
                    className={`p-2 text-right ${a != null && a < 0 ? "text-red-700" : ""}`}
                  >
                    {a == null ? "—" : formatAud(a)}
                  </td>
                ))}
              </tr>
            ))}
            <tr className="border-t border-border font-semibold">
              <td className="p-2">Closing variance</td>
              {sheet.closingVariance.map((a, i) => (
                <td key={i} className={`p-2 text-right ${a != null && a < 0 ? "text-red-700" : ""}`}>
                  {a == null ? "—" : formatAud(a)}
                </td>
              ))}
            </tr>
            <tr className="border-t border-border/50">
              <td className="p-2 font-medium">Net variance % of forecast</td>
              {sheet.weekCommencingDates.map((_, i) => (
                <td key={i} className="p-2 text-right">
                  {formatPct(pct[i])}
                </td>
              ))}
            </tr>
          </tbody>
        </table>
      </Panel>
    </div>
  );
}
