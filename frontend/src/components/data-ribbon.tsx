"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { api } from "@/lib/api";
import { notifyDatasetCleared, notifyForecastRun } from "@/lib/dataset-events";
import { CategoriesManager } from "@/components/categories-manager";

/** Compact always-visible data actions — reduced height, not hidden in menus. */
export function DataRibbon() {
  const router = useRouter();
  const [busy, setBusy] = useState(false);
  const [msg, setMsg] = useState<string | null>(null);
  const [categoriesOpen, setCategoriesOpen] = useState(false);

  async function run(action: () => Promise<unknown>, label: string) {
    setBusy(true);
    setMsg(null);
    try {
      await action();
      notifyForecastRun();
      notifyDatasetCleared();
      setMsg(label);
      router.refresh();
    } catch (e) {
      setMsg(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }

  const chip =
    "rounded px-2 py-0.5 text-[11px] font-medium transition disabled:opacity-50 border border-border/80 bg-white/80 hover:bg-accent-soft hover:border-accent/40 text-foreground";

  return (
    <>
      <div className="border-b border-border/60 bg-[rgba(24,40,91,0.04)]">
        <div className="mx-auto flex max-w-[100vw] flex-wrap items-center gap-1.5 px-3 py-1 md:px-4">
          <span className="mr-1 text-[10px] uppercase tracking-wide text-muted">Data</span>
          <button
            type="button"
            className={chip}
            onClick={() => router.push("/setup")}
          >
            Setup
          </button>
          <button
            type="button"
            disabled={busy}
            className={chip}
            onClick={() =>
              void run(async () => {
                await api.importBc();
              }, "BC refreshed")
            }
          >
            Refresh BC
          </button>
          <button
            type="button"
            disabled={busy}
            className={chip}
            onClick={() =>
              void run(async () => {
                await api.runForecast();
              }, "Forecast rebuilt")
            }
          >
            Run forecast
          </button>
          <button
            type="button"
            disabled={busy}
            className={chip}
            title="Rename, hide, or add cashflow payment/receipt rows"
            onClick={() => setCategoriesOpen(true)}
          >
            Edit categories
          </button>
          {msg ? <span className="ml-2 truncate text-[10px] text-muted">{msg}</span> : null}
        </div>
      </div>
      <CategoriesManager
        open={categoriesOpen}
        onClose={() => {
          setCategoriesOpen(false);
          router.refresh();
        }}
      />
    </>
  );
}
