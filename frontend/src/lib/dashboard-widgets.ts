import type { ExecutiveDashboardDto, ForecastScenario } from "@/lib/api";
import { formatAud } from "@/lib/utils";

export type WidgetSpan = 1 | 2 | 4;

export type DashboardWidgetType =
  | "kpi"
  | "cashPath"
  | "topMovers"
  | "drivers"
  | "scenarioBands"
  | "metric";

/** Built-in KPI keys from the executive API plus derived calcs. */
export type MetricCalc =
  | "opening"
  | "closing13"
  | "receipts13"
  | "payments13"
  | "net13"
  | "weeklyBurn"
  | "runwayWeeks"
  | "lowestClose"
  | "highestClose"
  | "bandSpread";

export type KpiWidgetSettings = { calc: MetricCalc };
export type CashPathSettings = {
  receipts: boolean;
  payments: boolean;
  closingCash: boolean;
};
export type TopMoversSettings = { count: 5 | 12 | 20 };
export type DriversSettings = Record<string, never>;
export type ScenarioBandsSettings = Record<string, never>;
export type MetricWidgetSettings = { calc: MetricCalc };

export type WidgetSettingsByType = {
  kpi: KpiWidgetSettings;
  cashPath: CashPathSettings;
  topMovers: TopMoversSettings;
  drivers: DriversSettings;
  scenarioBands: ScenarioBandsSettings;
  metric: MetricWidgetSettings;
};

export type DashboardWidgetInstance<T extends DashboardWidgetType = DashboardWidgetType> = {
  id: string;
  type: T;
  span: WidgetSpan;
  settings: WidgetSettingsByType[T];
};

export type DashboardLayoutPrefs = {
  version: 2;
  scenario: ForecastScenario;
  layout: DashboardWidgetInstance[];
};

export const METRIC_CALC_OPTIONS: { id: MetricCalc; label: string; hint: string }[] = [
  { id: "opening", label: "Opening cash", hint: "Setup opening balance" },
  { id: "closing13", label: "Cash @ week 13", hint: "Closing cash for selected scenario" },
  { id: "receipts13", label: "13-week receipts", hint: "Total inflows" },
  { id: "payments13", label: "13-week payments", hint: "Total outflows" },
  { id: "net13", label: "13-week net", hint: "Receipts − payments" },
  { id: "weeklyBurn", label: "Avg weekly burn", hint: "Payments ÷ 13" },
  { id: "runwayWeeks", label: "Runway (weeks)", hint: "Opening ÷ avg weekly burn" },
  { id: "lowestClose", label: "Lowest weekly close", hint: "Min closing cash in horizon" },
  { id: "highestClose", label: "Highest weekly close", hint: "Max closing cash in horizon" },
  { id: "bandSpread", label: "Scenario spread", hint: "High − Low week-13 close" },
];

export const WIDGET_CATALOG: {
  type: DashboardWidgetType;
  label: string;
  description: string;
  defaultSpan: WidgetSpan;
  defaultSettings: WidgetSettingsByType[DashboardWidgetType];
}[] = [
  {
    type: "kpi",
    label: "KPI tile",
    description: "One metric with a chosen calculation",
    defaultSpan: 1,
    defaultSettings: { calc: "closing13" } satisfies KpiWidgetSettings,
  },
  {
    type: "metric",
    label: "Derived metric",
    description: "Net, burn, runway, band spread, etc.",
    defaultSpan: 1,
    defaultSettings: { calc: "net13" } satisfies MetricWidgetSettings,
  },
  {
    type: "cashPath",
    label: "Cash path",
    description: "Receipts / payments / closing chart",
    defaultSpan: 4,
    defaultSettings: {
      receipts: true,
      payments: true,
      closingCash: true,
    } satisfies CashPathSettings,
  },
  {
    type: "topMovers",
    label: "Top movers",
    description: "Largest invoice impacts",
    defaultSpan: 4,
    defaultSettings: { count: 12 } satisfies TopMoversSettings,
  },
  {
    type: "drivers",
    label: "Drivers",
    description: "Largest week-level contributors",
    defaultSpan: 2,
    defaultSettings: {} satisfies DriversSettings,
  },
  {
    type: "scenarioBands",
    label: "Scenario bands",
    description: "Low / Mid / High week-13 close",
    defaultSpan: 2,
    defaultSettings: {} satisfies ScenarioBandsSettings,
  },
];

export function newWidgetId() {
  return `w_${Math.random().toString(36).slice(2, 10)}`;
}

export function createWidget(
  type: DashboardWidgetType,
  overrides?: Partial<Pick<DashboardWidgetInstance, "span" | "settings">>,
): DashboardWidgetInstance {
  const cat = WIDGET_CATALOG.find((c) => c.type === type)!;
  return {
    id: newWidgetId(),
    type,
    span: overrides?.span ?? cat.defaultSpan,
    settings: (overrides?.settings ?? structuredClone(cat.defaultSettings)) as WidgetSettingsByType[typeof type],
  };
}

export const defaultDashboardLayout: DashboardLayoutPrefs = {
  version: 2,
  scenario: "Expected",
  layout: [
    createWidget("kpi", { settings: { calc: "opening" } }),
    createWidget("kpi", { settings: { calc: "closing13" } }),
    createWidget("kpi", { settings: { calc: "receipts13" } }),
    createWidget("kpi", { settings: { calc: "payments13" } }),
    createWidget("cashPath"),
    createWidget("topMovers"),
  ],
};

/** Migrate v1 chip-bar prefs (or unknown) into a widget layout. */
export function normalizeDashboardPrefs(raw: unknown): DashboardLayoutPrefs {
  if (!raw || typeof raw !== "object") return cloneDefaultLayout();

  const obj = raw as Record<string, unknown>;
  if (obj.version === 2 && Array.isArray(obj.layout)) {
    return {
      version: 2,
      scenario: (obj.scenario as ForecastScenario) || "Expected",
      layout: obj.layout as DashboardWidgetInstance[],
    };
  }

  // v1: { scenario, widgets: {kpis, cashPath...}, series, topMoversCount }
  const scenario = (obj.scenario as ForecastScenario) || "Expected";
  const widgets = (obj.widgets ?? {}) as Record<string, boolean>;
  const series = (obj.series ?? {}) as Record<string, boolean>;
  const topMoversCount = ([5, 12, 20].includes(obj.topMoversCount as number)
    ? obj.topMoversCount
    : 12) as 5 | 12 | 20;

  const layout: DashboardWidgetInstance[] = [];
  if (widgets.kpis !== false) {
    layout.push(
      createWidget("kpi", { settings: { calc: "opening" } }),
      createWidget("kpi", { settings: { calc: "closing13" } }),
      createWidget("kpi", { settings: { calc: "receipts13" } }),
      createWidget("kpi", { settings: { calc: "payments13" } }),
    );
  }
  if (widgets.scenarioBands) layout.push(createWidget("scenarioBands"));
  if (widgets.cashPath !== false) {
    layout.push(
      createWidget("cashPath", {
        settings: {
          receipts: series.receipts !== false,
          payments: series.payments !== false,
          closingCash: series.closingCash !== false,
        },
      }),
    );
  }
  if (widgets.drivers) layout.push(createWidget("drivers"));
  if (widgets.topMovers !== false) {
    layout.push(createWidget("topMovers", { settings: { count: topMoversCount } }));
  }

  return { version: 2, scenario, layout: layout.length ? layout : cloneDefaultLayout().layout };
}

function cloneDefaultLayout(): DashboardLayoutPrefs {
  return {
    version: 2,
    scenario: "Expected",
    layout: defaultDashboardLayout.layout.map((w) => ({
      ...w,
      id: newWidgetId(),
      settings: structuredClone(w.settings),
    })),
  };
}

export type ComputedMetric = {
  label: string;
  value: number;
  unit: "AUD" | "weeks" | "ratio";
  display: string;
  lineageLineId?: string;
};

export function computeMetric(
  calc: MetricCalc,
  data: ExecutiveDashboardDto,
): ComputedMetric {
  const closings = data.weeklyTotals.map((w) => w.closingCash);
  const lowest = closings.length ? Math.min(...closings) : data.openingCash;
  const highest = closings.length ? Math.max(...closings) : data.openingCash;
  const net = data.totalInflows - data.totalOutflows;
  const weeklyBurn = data.totalOutflows / 13;
  const runway = weeklyBurn > 0 ? data.openingCash / weeklyBurn : 0;

  const bands = data.scenarioComparisons ?? [];
  const low = bands.find((b) => b.band === "Low")?.closingCashWeek13;
  const high = bands.find((b) => b.band === "High")?.closingCashWeek13;
  const spread = low != null && high != null ? high - low : 0;

  const kpiLine = (key: string) => data.kpis.find((k) => k.key === key)?.lineageLineId;

  switch (calc) {
    case "opening":
      return {
        label: "Opening cash",
        value: data.openingCash,
        unit: "AUD",
        display: formatAud(data.openingCash),
        lineageLineId: kpiLine("opening"),
      };
    case "closing13":
      return {
        label: `Cash @ week 13 (${data.scenario})`,
        value: data.closingCashWeek13,
        unit: "AUD",
        display: formatAud(data.closingCashWeek13),
        lineageLineId: kpiLine("closing13"),
      };
    case "receipts13":
      return {
        label: "13-week receipts",
        value: data.totalInflows,
        unit: "AUD",
        display: formatAud(data.totalInflows),
        lineageLineId: kpiLine("inflows13"),
      };
    case "payments13":
      return {
        label: "13-week payments",
        value: data.totalOutflows,
        unit: "AUD",
        display: formatAud(data.totalOutflows),
        lineageLineId: kpiLine("outflows13"),
      };
    case "net13":
      return {
        label: "13-week net",
        value: net,
        unit: "AUD",
        display: formatAud(net),
      };
    case "weeklyBurn":
      return {
        label: "Avg weekly burn",
        value: weeklyBurn,
        unit: "AUD",
        display: formatAud(weeklyBurn),
      };
    case "runwayWeeks":
      return {
        label: "Runway (weeks)",
        value: runway,
        unit: "weeks",
        display: weeklyBurn > 0 ? `${runway.toFixed(1)} wks` : "—",
      };
    case "lowestClose":
      return {
        label: "Lowest weekly close",
        value: lowest,
        unit: "AUD",
        display: formatAud(lowest),
      };
    case "highestClose":
      return {
        label: "Highest weekly close",
        value: highest,
        unit: "AUD",
        display: formatAud(highest),
      };
    case "bandSpread":
      return {
        label: "Scenario spread (H−L)",
        value: spread,
        unit: "AUD",
        display: formatAud(spread),
      };
  }
}

export function spanClass(span: WidgetSpan) {
  if (span === 4) return "col-span-1 md:col-span-2 xl:col-span-4";
  if (span === 2) return "col-span-1 md:col-span-2";
  return "col-span-1";
}
