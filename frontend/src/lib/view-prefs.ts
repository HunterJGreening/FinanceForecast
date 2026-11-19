"use client";

import type { CashflowLayer } from "@/lib/api";
import {
  DashboardLayoutPrefs,
  defaultDashboardLayout,
  normalizeDashboardPrefs,
} from "@/lib/dashboard-widgets";

export const DASHBOARD_PREFS_KEY = "dfh.dashboard.prefs";
export const CASHFLOW_PREFS_KEY = "dfh.cashflow.prefs";

export type DashboardPrefs = DashboardLayoutPrefs;

export type CashflowPrefs = {
  visibleLayers: Record<CashflowLayer, boolean>;
};

export const defaultDashboardPrefs: DashboardPrefs = defaultDashboardLayout;

export const defaultCashflowPrefs: CashflowPrefs = {
  visibleLayers: {
    base: false,
    recurring: false,
    adjustments: false,
    adjusted: true,
    rolling: true,
  },
};

function isBrowser() {
  return typeof window !== "undefined";
}

export function loadPrefs<T extends object>(key: string, defaults: T): T {
  if (!isBrowser()) return defaults;
  try {
    const raw = window.localStorage.getItem(key);
    if (!raw) return defaults;
    const parsed = JSON.parse(raw) as unknown;
    if (key === DASHBOARD_PREFS_KEY) {
      return normalizeDashboardPrefs(parsed) as T;
    }
    return deepMergeObjects(defaults, parsed as Partial<T>);
  } catch {
    return defaults;
  }
}

function deepMergeObjects<T extends object>(defaults: T, partial: Partial<T>): T {
  const out = { ...defaults };
  for (const key of Object.keys(partial) as (keyof T)[]) {
    const value = partial[key];
    if (value == null) continue;
    const base = defaults[key];
    if (
      typeof value === "object" &&
      !Array.isArray(value) &&
      typeof base === "object" &&
      base != null &&
      !Array.isArray(base)
    ) {
      out[key] = { ...(base as object), ...(value as object) } as T[keyof T];
    } else {
      out[key] = value as T[keyof T];
    }
  }
  return out;
}

export function savePrefs<T>(key: string, value: T): void {
  if (!isBrowser()) return;
  try {
    window.localStorage.setItem(key, JSON.stringify(value));
  } catch {
    /* ignore quota / private mode */
  }
}
