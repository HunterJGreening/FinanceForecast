"use client";

import { useCallback, useEffect, useState } from "react";
import { api, ExecutiveDashboardDto } from "@/lib/api";
import { LineageDrawer } from "@/components/lineage-drawer";
import { DashboardWidgetGrid } from "@/components/dashboard-widget-grid";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import { useOnDatasetCleared } from "@/lib/dataset-events";
import {
  DashboardWidgetInstance,
  normalizeDashboardPrefs,
} from "@/lib/dashboard-widgets";
import {
  DASHBOARD_PREFS_KEY,
  DashboardPrefs,
  defaultDashboardPrefs,
  loadPrefs,
  savePrefs,
} from "@/lib/view-prefs";

export default function DashboardPage() {
  const [prefs, setPrefs] = useState<DashboardPrefs>(defaultDashboardPrefs);
  const [prefsReady, setPrefsReady] = useState(false);
  const [data, setData] = useState<ExecutiveDashboardDto | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [lineage, setLineage] = useState<{ type: string; id: string } | null>(null);

  useEffect(() => {
    setPrefs(loadPrefs(DASHBOARD_PREFS_KEY, defaultDashboardPrefs));
    setPrefsReady(true);
  }, []);

  const persist = useCallback((next: DashboardPrefs) => {
    const normalized = normalizeDashboardPrefs(next);
    setPrefs(normalized);
    savePrefs(DASHBOARD_PREFS_KEY, normalized);
  }, []);

  const load = useCallback(() => {
    setLoading(true);
    return api
      .dashboard()
      .then(setData)
      .catch((e) => {
        setData(null);
        setError(e.message);
      })
      .finally(() => setLoading(false));
  }, []);

  useEffect(() => {
    if (!prefsReady) return;
    setError(null);
    void load();
  }, [prefsReady, load]);

  useOnDatasetCleared(() => {
    setData(null);
    setLineage(null);
    setError(null);
    setLoading(true);
    void load();
  });

  function setLayout(layout: DashboardWidgetInstance[]) {
    persist({ ...prefs, layout });
  }

  return (
    <div>
      <PageHeader
        title="Executive Dashboard"
        description="Build your board — drag widgets, change calculations, add metrics like net, burn, and runway."
      />

      {loading ? <LoadingState /> : null}
      {error ? <ErrorState message={error} /> : null}
      {!loading && !error && data && !data.forecastRunId ? (
        <Panel>
          <EmptyState
            title="No forecast yet"
            detail="Accept AR/AP open items, then run a forecast to populate evidence-backed KPIs."
          />
        </Panel>
      ) : null}

      {data?.forecastRunId ? (
        <DashboardWidgetGrid
          layout={prefs.layout}
          data={data}
          scenario="Expected"
          onChangeLayout={setLayout}
          onOpenLineage={(id) => setLineage({ type: "ForecastLine", id })}
        />
      ) : null}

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
