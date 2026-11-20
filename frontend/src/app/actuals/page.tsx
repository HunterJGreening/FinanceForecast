"use client";

import Link from "next/link";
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

  const anyClosed = sheet.weekClosed.some(Boolean);

  return (
    <div className="mx-auto max-w-[1400px] px-3 py-6">
      <PageHeader
        title="Actuals"
        description={
          anyClosed
            ? `Bank totals for closed weeks (last closed = W${sheet.lastClosedWeek}). Open weeks stay blank until you close them on Setup.`
            : "No weeks closed yet — Actuals stay blank until you set Last closed week on Setup."
        }
      />
      {error ? (
        <div className="mb-3">
          <ErrorState message={error} />
        </div>
      ) : null}

      {!anyClosed ? (
        <Panel className="mb-4 p-5">
          <p className="text-sm font-semibold">Why everything is “—”</p>
          <p className="mt-1 text-sm text-muted">
            Your bank is loaded, but <span className="font-medium text-foreground">Last closed week</span>{" "}
            is still 0. Actuals only fill weeks you’ve marked finished (Excel D behaviour).
          </p>
          <p className="mt-3 text-sm">
            <Link href="/setup" className="text-accent underline-offset-2 hover:underline">
              Open Setup
            </Link>
            {" → set "}
            <span className="font-medium">Last closed week</span>
            {" to 1 (or higher), Save, then refresh this page."}
          </p>
        </Panel>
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
