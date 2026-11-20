"use client";

import { useEffect } from "react";

/** Fired when CSV/BC/Excel dataset is removed so every screen can wipe local state. */
export const DATASET_CLEARED_EVENT = "dfh:dataset-cleared";

/** Fired after data ribbon → Run forecast so Actuals / Variance / Cashflow / etc. can refetch. */
export const FORECAST_RUN_EVENT = "dfh:forecast-run";

export function notifyDatasetCleared() {
  if (typeof window === "undefined") return;
  sessionStorage.setItem(DATASET_CLEARED_EVENT, String(Date.now()));
  window.dispatchEvent(new Event(DATASET_CLEARED_EVENT));
}

export function useOnDatasetCleared(onCleared: () => void) {
  useEffect(() => {
    const run = () => onCleared();
    window.addEventListener(DATASET_CLEARED_EVENT, run);
    return () => window.removeEventListener(DATASET_CLEARED_EVENT, run);
  }, [onCleared]);
}

export function notifyForecastRun() {
  if (typeof window === "undefined") return;
  const stamp = String(Date.now());
  sessionStorage.setItem(FORECAST_RUN_EVENT, stamp);
  // localStorage so other tabs can refresh Actuals / Variance too
  try {
    localStorage.setItem(FORECAST_RUN_EVENT, stamp);
  } catch {
    // private mode / quota — same-tab event still fires
  }
  window.dispatchEvent(new Event(FORECAST_RUN_EVENT));
}

export function useOnForecastRun(onRun: () => void) {
  useEffect(() => {
    const run = () => onRun();
    const onStorage = (e: StorageEvent) => {
      if (e.key === FORECAST_RUN_EVENT) onRun();
    };
    window.addEventListener(FORECAST_RUN_EVENT, run);
    window.addEventListener("storage", onStorage);
    return () => {
      window.removeEventListener(FORECAST_RUN_EVENT, run);
      window.removeEventListener("storage", onStorage);
    };
  }, [onRun]);
}
