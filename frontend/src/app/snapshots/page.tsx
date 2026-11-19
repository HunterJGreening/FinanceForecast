"use client";

import { useEffect, useState } from "react";
import { api, SnapshotsSheetDto } from "@/lib/api";
import { formatAud, formatDate } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";

export default function SnapshotsPage() {
  const [sheet, setSheet] = useState<SnapshotsSheetDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = () =>
    api
      .getSnapshots()
      .then(setSheet)
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));

  useEffect(() => {
    load();
  }, []);

  if (loading) return <LoadingState label="Loading snapshots…" />;
  if (!sheet) return <ErrorState message={error ?? "No snapshots"} />;

  return (
    <div className="mx-auto max-w-4xl px-4 py-6">
      <PageHeader
        title="Forecast snapshots"
        description="Lock the current rolling forecast column for a week. Variance compares actuals to this lock."
      />
      {error ? <ErrorState message={error} /> : null}
      <Panel className="space-y-3 p-4">
        {sheet.weeks.map((w, i) => (
          <div
            key={w.weekNumber}
            className="flex flex-wrap items-center justify-between gap-3 border-b border-border/50 py-2"
          >
            <div>
              <div className="font-medium">
                Week {w.weekNumber} · {formatDate(sheet.weekCommencingDates[i])}
              </div>
              <div className="text-sm text-muted">
                {w.locked ? "Locked" : "Live"}
                {w.amounts?.closing != null ? ` · closing ${formatAud(w.amounts.closing)}` : ""}
              </div>
            </div>
            <div className="flex gap-2">
              {!w.locked ? (
                <Button
                  disabled={busy}
                  onClick={async () => {
                    setBusy(true);
                    try {
                      setSheet(await api.lockSnapshot(w.weekNumber));
                    } catch (e) {
                      setError(e instanceof Error ? e.message : String(e));
                    } finally {
                      setBusy(false);
                    }
                  }}
                >
                  Lock week
                </Button>
              ) : (
                <Button
                  variant="secondary"
                  disabled={busy}
                  onClick={async () => {
                    setBusy(true);
                    setSheet(await api.unlockSnapshot(w.weekNumber));
                    setBusy(false);
                  }}
                >
                  Unlock
                </Button>
              )}
            </div>
          </div>
        ))}
      </Panel>
    </div>
  );
}
