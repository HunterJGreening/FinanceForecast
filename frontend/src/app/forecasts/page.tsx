"use client";

import Link from "next/link";
import { Fragment, useEffect, useMemo, useRef, useState } from "react";
import { ChevronDown, ChevronRight, GripVertical, Pencil, Plus, Trash2 } from "lucide-react";
import {
  api,
  CASHFLOW_LINE_KEYS,
  CASHFLOW_LINE_LABELS,
  CashflowCellFormulaDto,
  CashflowContributorDto,
  CashflowLayer,
  CashflowRowDto,
  CashflowSheetDto,
  DataSourceStatusDto,
  ForecastScenario,
  ForecastSetupDto,
  NamedManualLineDto,
  PLANNED_CASH_KEYS,
} from "@/lib/api";
import { cn, formatAud, formatDate } from "@/lib/utils";

/** Min week width fits full AUD figures; parent scrolls horizontally. Last col = W1–W13 total. */
const WEEK_GRID =
  "grid w-max min-w-full grid-cols-[minmax(6.75rem,9.5rem)_repeat(13,minmax(5.5rem,1fr))_minmax(5.75rem,1fr)]";
import { Button } from "@/components/ui/button";
import { CategoriesManager } from "@/components/categories-manager";
import { Modal } from "@/components/ui/modal";
import { EmptyState, ErrorState, LoadingState, PageHeader, Panel } from "@/components/ui/panel";
import { ControlChip, ControlGroup, ViewControlsBar } from "@/components/view-controls";
import { notifyForecastRun, useOnDatasetCleared, useOnForecastRun } from "@/lib/dataset-events";
import { canSaveLocalFiles, saveOverLocalFile } from "@/lib/local-file";
import {
  CASHFLOW_PREFS_KEY,
  CashflowPrefs,
  defaultCashflowPrefs,
  loadPrefs,
  savePrefs,
} from "@/lib/view-prefs";

type CategoryOption = { key: string; label: string };

const DND_MIME = "application/x-cashflow-move";
/** Matches backend CashflowLineItemCatalog.InvoicePrefix — not movable via invoice drag. */
const RECURRING_INVOICE_PREFIX = "REC-";
/** Categories that expand into per-customer / per-supplier child rows. */
const EXPANDABLE_CATEGORY_KEYS = new Set(["customer_receipts", "vendor_payments", "suppliers"]);
/** Single-model cashflow views only. */
const PRIMARY_LAYERS: CashflowLayer[] = ["adjusted", "rolling"];

function isManualContributor(c: CashflowContributorDto) {
  return c.invoiceNumber.toUpperCase() === "MANUAL";
}

function isMovableInvoice(c: CashflowContributorDto) {
  const inv = c.invoiceNumber.toUpperCase();
  return !inv.startsWith(RECURRING_INVOICE_PREFIX) && inv !== "MANUAL";
}

function reviewHref(c: CashflowContributorDto): string | null {
  if (!isMovableInvoice(c)) return null;
  const side =
    c.reviewSide === "ar" || c.reviewSide === "ap"
      ? c.reviewSide
      : c.flow === "Inflow"
        ? "ar"
        : "ap";
  return `/${side}?invoice=${encodeURIComponent(c.invoiceNumber)}`;
}

function reviewSideLabel(c: CashflowContributorDto) {
  if (c.reviewSide === "ar" || c.flow === "Inflow") return "AR";
  return "AP";
}

function partyIdLabel(c: CashflowContributorDto) {
  return c.reviewSide === "ap" || c.flow === "Outflow" ? "Vendor ID" : "Customer ID";
}

function canExpandCategory(
  layerId: CashflowLayer,
  categoryKey: string,
  hasManualChildren = false,
) {
  // Recurring layer uses typed amounts, not AR/AP invoice drag.
  if (layerId === "recurring") return false;
  if (EXPANDABLE_CATEGORY_KEYS.has(categoryKey)) return true;
  // Named manual rows can live under any forecast line (e.g. Other Payments).
  // Expand on Rolling B for viewing only — edits happen on Adjusted A.
  return hasManualChildren && (layerId === "adjusted" || layerId === "rolling");
}

type PartyWeekRow = {
  partyName: string;
  weekAmounts: number[];
  total: number;
  isManual?: boolean;
};

type MoveLine = {
  lineId: string;
  amount: number;
  label: string;
  /** Source week for this invoice (companies must stay in one week). */
  week: number;
  partyName: string;
};

type MovePayload = {
  categoryKey: string;
  fromWeek: number;
  lines: MoveLine[];
};

function weekHeaderDate(periodEnd: string) {
  const d = new Date(periodEnd);
  if (Number.isNaN(d.getTime())) return formatDate(periodEnd);
  return new Intl.DateTimeFormat("en-AU", { day: "numeric", month: "short" }).format(d);
}

function rowTone(row: CashflowRowDto) {
  if (row.kind === "Opening" || row.kind === "Closing" || row.kind === "Headroom")
    return "font-semibold text-foreground";
  if (row.kind === "InflowTotal" || row.kind === "OutflowTotal" || row.kind === "Net")
    return "font-semibold bg-surface/80";
  if (row.kind === "Basis") return "text-muted text-[11px]";
  if (row.isPlaceholder) return "text-muted";
  return "text-foreground";
}

function parsePayload(raw: string | undefined): MovePayload | null {
  if (!raw) return null;
  try {
    const parsed = JSON.parse(raw) as MovePayload;
    if (!parsed.categoryKey || !parsed.fromWeek || !Array.isArray(parsed.lines)) return null;
    parsed.lines = parsed.lines.map((l) => ({
      ...l,
      week: l.week ?? parsed.fromWeek,
      partyName: l.partyName ?? l.label?.split(" · ")[0] ?? "",
    }));
    return parsed;
  } catch {
    return null;
  }
}

type PushFileKind = "csv" | "xlsx";

/** Matches the header data-source badge: CSV file, Excel workbook, or a source with no file. */
function activePushKind(status: DataSourceStatusDto | null): PushFileKind | "other" | null {
  if (!status) return null;
  if (status.activeSource === "PaymentHistoryCsv") return "csv";
  if (status.activeSource === "ExcelUpload") return "xlsx";
  if (status.activeSource === "BusinessCentral" || status.activeSource === "MockBusinessCentral")
    return "other";
  return null;
}

function uploadedPushKind(name: string): PushFileKind | null {
  const lower = name.toLowerCase();
  if (lower.endsWith(".csv") || lower.endsWith(".txt")) return "csv";
  if (lower.endsWith(".xlsx")) return "xlsx";
  return null;
}

const layers: {
  id: CashflowLayer;
  label: string;
  formula: string;
  href?: string;
  hrefLabel?: string;
}[] = [
  {
    id: "adjusted",
    label: "Combined forecast (Excel C = A+B)",
    formula: "Base AR/AP + Manual (B) — live forecast, ignores bank actuals",
  },
  {
    id: "rolling",
    label: "Rolling forecast (Excel D)",
    formula: "View only · Actuals if week closed, else Combined (C) — edit on Combined",
    href: "/actuals",
    hrefLabel: "Actuals",
  },
];

function cellFormulaTitle(formula: CashflowCellFormulaDto | null | undefined, displayAmount: string) {
  if (!formula?.formula) return displayAmount;
  const parts = formula.inputs
    .map((inp) => `${inp.label} ${formatAud(inp.amount)}`)
    .join(" · ");
  return parts ? `${formula.formula} · ${parts}` : formula.formula;
}

function isFormulaKind(kind: CashflowRowDto["kind"]) {
  return (
    kind === "Opening" ||
    kind === "InflowTotal" ||
    kind === "OutflowTotal" ||
    kind === "Net" ||
    kind === "Closing" ||
    kind === "Headroom" ||
    kind === "Inflow" ||
    kind === "Outflow"
  );
}

export default function ForecastsPage() {
  const [prefs, setPrefs] = useState<CashflowPrefs>(defaultCashflowPrefs);
  const [prefsReady, setPrefsReady] = useState(false);
  const [sheets, setSheets] = useState<Partial<Record<CashflowLayer, CashflowSheetDto>>>({});
  const [setup, setSetup] = useState<Pick<ForecastSetupDto, "businessName" | "currency"> | null>(
    null,
  );
  const [categoryOptions, setCategoryOptions] = useState<CategoryOption[]>(() =>
    CASHFLOW_LINE_KEYS.map((key) => ({ key, label: CASHFLOW_LINE_LABELS[key] })),
  );
  const [categoriesOpen, setCategoriesOpen] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  /** When true, Adjusted Forecast A shows edit chrome (grips, borders) and accepts moves / typed amounts. */
  const [tableEditing, setTableEditing] = useState(false);
  const [updateMessage, setUpdateMessage] = useState<string | null>(null);
  const [pushConfirmOpen, setPushConfirmOpen] = useState(false);
  const [pushConfirmed, setPushConfirmed] = useState(false);
  const [sourceStatus, setSourceStatus] = useState<DataSourceStatusDto | null>(null);
  const [sourceLoaded, setSourceLoaded] = useState(false);
  const [pushArFile, setPushArFile] = useState<File | null>(null);
  const [pushApFile, setPushApFile] = useState<File | null>(null);
  const updateFileRef = useRef<HTMLInputElement>(null);
  const pullFileRef = useRef<HTMLInputElement>(null);
  const pushArFileRef = useRef<HTMLInputElement>(null);
  const pushApFileRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    setPrefs(loadPrefs(CASHFLOW_PREFS_KEY, defaultCashflowPrefs));
    setPrefsReady(true);
  }, []);

  const refreshSource = () =>
    api
      .dataSourceStatus()
      .then((status) => {
        setSourceStatus(status);
        return status;
      })
      .catch(() => {
        setSourceStatus(null);
        return null;
      })
      .finally(() => setSourceLoaded(true));

  useEffect(() => {
    void refreshSource();
  }, []);

  const updatePrefs = (patch: (prev: CashflowPrefs) => CashflowPrefs) => {
    setPrefs((prev) => {
      const next = patch(prev);
      savePrefs(CASHFLOW_PREFS_KEY, next);
      return next;
    });
  };

  const scenario: ForecastScenario = "Expected";
  const visibleLayerIds = PRIMARY_LAYERS.filter((id) => prefs.visibleLayers[id] !== false);

  const [drill, setDrill] = useState<{
    layer: CashflowLayer;
    categoryKey: string;
    label: string;
    week: number;
    partyName?: string;
  } | null>(null);
  /** Invoice expanded in the drill drawer for key dates / IDs. */
  const [drillInspectId, setDrillInspectId] = useState<string | null>(null);
  /** Expanded Customer receipts / Suppliers rows keyed as `${layerId}:${categoryKey}`. */
  const [expandedCategories, setExpandedCategories] = useState<Set<string>>(() => new Set());
  const [adjustLineId, setAdjustLineId] = useState<string | null>(null);
  const [adjustLabel, setAdjustLabel] = useState("");
  const [adjustWeek, setAdjustWeek] = useState(1);
  const [newAmount, setNewAmount] = useState("");
  const [reason, setReason] = useState("");

  const [dragging, setDragging] = useState<MovePayload | null>(null);
  const [dropTarget, setDropTarget] = useState<{ categoryKey: string; week: number } | null>(null);
  const [dropWeek, setDropWeek] = useState<number | null>(null);
  const [dragGhost, setDragGhost] = useState<{ x: number; y: number; label: string } | null>(null);
  const dragPayloadRef = useRef<MovePayload | null>(null);
  const dropTargetRef = useRef<{ categoryKey: string; week: number } | null>(null);
  /** Suppress click-open after a successful cell drag. */
  const didDragRef = useRef(false);
  /** Pointer drag — HTML5 DnD is unreliable inside scroll-x grids. */
  const pointerDragRef = useRef<{
    pointerId: number;
    startX: number;
    startY: number;
    armed: boolean;
    payload: MovePayload;
  } | null>(null);

  const [planEdit, setPlanEdit] = useState<{
    categoryKey: string;
    label: string;
    week: number;
    layer: CashflowLayer;
    currentAmount: number;
    /** Named manual party row (typed under Vendor Payments etc.). */
    manualName?: string;
  } | null>(null);
  const [planAmount, setPlanAmount] = useState("");
  const [planRepeatWeekly, setPlanRepeatWeekly] = useState(false);

  const [namedLines, setNamedLines] = useState<NamedManualLineDto[]>([]);
  const [addManual, setAddManual] = useState<{
    categoryKey: string;
    layer: CashflowLayer;
  } | null>(null);
  const [addManualName, setAddManualName] = useState("");
  const [addManualCategory, setAddManualCategory] = useState("vendor_payments");
  const [addManualWeek, setAddManualWeek] = useState(1);
  const [addManualAmount, setAddManualAmount] = useState("");

  /** When on, invoices are grouped by company and clicking one selects the whole company. */
  const [groupByCompany, setGroupByCompany] = useState(true);
  const [selectedLineIds, setSelectedLineIds] = useState<Set<string>>(() => new Set());

  function toggleExpanded(layerId: CashflowLayer, categoryKey: string) {
    const key = `${layerId}:${categoryKey}`;
    setExpandedCategories((prev) => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });
  }

  function isExpanded(layerId: CashflowLayer, categoryKey: string) {
    return expandedCategories.has(`${layerId}:${categoryKey}`);
  }

  const load = (opts?: { scenario?: ForecastScenario; layerIds?: CashflowLayer[] }) => {
    const sc = opts?.scenario ?? scenario;
    const ids = opts?.layerIds ?? visibleLayerIds;
    const toFetch = ids.length > 0 ? ids : (["rolling"] as CashflowLayer[]);
    return Promise.all([
      api.getSetup().catch(() => null),
      api.listNamedManualLines().catch(() => [] as NamedManualLineDto[]),
      ...toFetch.map((id) =>
        api
          .latestCashflow(sc, id)
          .then((sheet) => [id, sheet] as const)
          .catch(() => [id, null] as const),
      ),
    ])
      .then(([setupInfo, named, ...entries]) => {
        const fullSetup = setupInfo as ForecastSetupDto | null;
        setSetup(
          fullSetup
            ? { businessName: fullSetup.businessName, currency: fullSetup.currency }
            : null,
        );
        if (fullSetup?.lineItems?.length) {
          setCategoryOptions(
            fullSetup.lineItems
              .filter((i) => !i.bankOnly && !i.hidden)
              .map((i) => ({
                key: i.key,
                label: fullSetup.lineItemLabels?.[i.key] || i.defaultLabel,
              })),
          );
        }
        setNamedLines(named as NamedManualLineDto[]);
        const next: Partial<Record<CashflowLayer, CashflowSheetDto>> = {};
        for (const entry of entries) {
          const [id, sheet] = entry as [CashflowLayer, CashflowSheetDto | null];
          if (sheet) next[id] = sheet;
        }
        setSheets(next);
      })
      .finally(() => setLoading(false));
  };

  useEffect(() => {
    if (!prefsReady) return;
    setLoading(true);
    void load({ scenario: "Expected", layerIds: visibleLayerIds });
    // eslint-disable-next-line react-hooks/exhaustive-deps -- reload when visibility change
  }, [
    prefsReady,
    prefs.visibleLayers.adjusted,
    prefs.visibleLayers.rolling,
  ]);

  useOnDatasetCleared(() => {
    setSheets({});
    setSetup(null);
    setDrill(null);
    setDrillInspectId(null);
    setAdjustLineId(null);
    setDragging(null);
    setDropTarget(null);
    setDropWeek(null);
    setError(null);
    setSourceStatus(null);
    setLoading(true);
    void refreshSource();
    void load();
  });

  // Setup / AR / AP / import / Run forecast → refresh cashflow (opening cash, lags, invoices).
  useOnForecastRun(() => {
    setLoading(true);
    void refreshSource();
    void load();
  });

  const hasAnySheet = visibleLayerIds.some((id) => sheets[id]);

  function toggleLayer(id: CashflowLayer) {
    updatePrefs((p) => {
      const currentlyOn = layers.filter((l) => p.visibleLayers[l.id]).length;
      const turningOff = p.visibleLayers[id];
      if (turningOff && currentlyOn <= 1) return p;
      return {
        ...p,
        visibleLayers: { ...p.visibleLayers, [id]: !p.visibleLayers[id] },
      };
    });
  }

  const contributorsByLayerCell = useMemo(() => {
    const map = new Map<string, CashflowContributorDto[]>();
    for (const l of layers) {
      const sheet = sheets[l.id];
      if (!sheet) continue;
      for (const c of sheet.contributors ?? []) {
        const key = `${l.id}:${c.categoryKey}:${c.week}`;
        const list = map.get(key) ?? [];
        list.push(c);
        map.set(key, list);
      }
    }
    return map;
  }, [sheets]);

  const namedByCategory = useMemo(() => {
    const map = new Map<string, NamedManualLineDto[]>();
    for (const row of namedLines) {
      const list = map.get(row.lineItemKey) ?? [];
      list.push(row);
      map.set(row.lineItemKey, list);
    }
    return map;
  }, [namedLines]);

  /** Party × week amounts for expandable categories, keyed `${layerId}:${categoryKey}`. */
  const partyRowsByLayerCategory = useMemo(() => {
    const map = new Map<string, PartyWeekRow[]>();
    const categoryKeys = new Set<string>([
      ...EXPANDABLE_CATEGORY_KEYS,
      ...namedLines.map((n) => n.lineItemKey),
    ]);
    for (const l of layers) {
      const sheet = sheets[l.id];
      if (!sheet) continue;
      for (const categoryKey of categoryKeys) {
        const manualChildren = namedByCategory.get(categoryKey) ?? [];
        if (!canExpandCategory(l.id, categoryKey, manualChildren.length > 0)) continue;

        const byParty = new Map<string, { weeks: number[]; isManual: boolean }>();
        for (const c of sheet.contributors ?? []) {
          if (c.categoryKey !== categoryKey || c.amount === 0) continue;
          if (c.week < 1 || c.week > 13) continue;
          if (isManualContributor(c)) continue; // named lines merged below (keeps zero rows)
          const cur = byParty.get(c.partyName) ?? {
            weeks: Array.from({ length: 13 }, () => 0),
            isManual: false,
          };
          cur.weeks[c.week - 1] += c.amount;
          byParty.set(c.partyName, cur);
        }
        for (const n of manualChildren) {
          const weeks = [...(n.weekAmounts ?? Array.from({ length: 13 }, () => 0))];
          while (weeks.length < 13) weeks.push(0);
          byParty.set(n.name, { weeks: weeks.slice(0, 13), isManual: true });
        }

        const rows: PartyWeekRow[] = [...byParty.entries()]
          .map(([partyName, { weeks, isManual }]) => ({
            partyName,
            weekAmounts: weeks,
            total: weeks.reduce((s, a) => s + a, 0),
            isManual,
          }))
          .filter((r) => r.isManual || r.total !== 0)
          .sort((a, b) => {
            if (a.isManual !== b.isManual) return a.isManual ? 1 : -1;
            return a.partyName.localeCompare(b.partyName);
          });
        map.set(`${l.id}:${categoryKey}`, rows);
      }
    }
    return map;
  }, [sheets, namedLines, namedByCategory]);

  const drillContributors = useMemo(() => {
    if (!drill) return [] as CashflowContributorDto[];
    const cell =
      contributorsByLayerCell.get(`${drill.layer}:${drill.categoryKey}:${drill.week}`) ?? [];
    if (drill.partyName) return cell.filter((c) => c.partyName === drill.partyName);
    return cell;
  }, [contributorsByLayerCell, drill]);

  const drillCompanyGroups = useMemo(() => {
    const map = new Map<string, CashflowContributorDto[]>();
    for (const c of drillContributors) {
      const list = map.get(c.partyName) ?? [];
      list.push(c);
      map.set(c.partyName, list);
    }
    return [...map.entries()]
      .map(([partyName, items]) => ({
        partyName,
        items,
        total: items.reduce((s, x) => s + x.amount, 0),
      }))
      .sort((a, b) => a.partyName.localeCompare(b.partyName));
  }, [drillContributors]);

  const drillFormula = useMemo(() => {
    if (!drill) return null as CashflowCellFormulaDto | null;
    const row = sheets[drill.layer]?.rows.find((r) => r.categoryKey === drill.categoryKey);
    return row?.weekFormulas?.[drill.week - 1] ?? null;
  }, [drill, sheets]);

  const drillCellTotal = useMemo(() => {
    if (!drill) return 0;
    if (drillContributors.length > 0) {
      return drillContributors.reduce((s, c) => s + c.amount, 0);
    }
    const row = sheets[drill.layer]?.rows.find((r) => r.categoryKey === drill.categoryKey);
    return row?.weekAmounts[drill.week - 1] ?? 0;
  }, [drill, drillContributors, sheets]);

  const drillCategoryWeekAmounts = useMemo(() => {
    if (!drill) return Array.from({ length: 13 }, () => 0);
    const row = sheets[drill.layer]?.rows.find((r) => r.categoryKey === drill.categoryKey);
    const amounts = row?.weekAmounts ?? [];
    return Array.from({ length: 13 }, (_, i) => amounts[i] ?? 0);
  }, [drill, sheets]);

  const selectedPartyNames = useMemo(() => {
    const names = new Set<string>();
    for (const c of drillContributors) {
      if (selectedLineIds.has(c.lineId)) names.add(c.partyName);
    }
    return names;
  }, [drillContributors, selectedLineIds]);

  const selectedMoveTotal = useMemo(() => {
    if (!drill || selectedPartyNames.size === 0) return 0;
    return partyLinesAcrossWeeks(drill.layer, drill.categoryKey, selectedPartyNames).reduce(
      (s, l) => s + l.amount,
      0,
    );
    // partyLinesAcrossWeeks closes over sheets; refresh when sheet or selection changes
    // eslint-disable-next-line react-hooks/exhaustive-deps -- sheets via partyLinesAcrossWeeks
  }, [drill, selectedPartyNames, sheets]);

  const allDrillSelected =
    drillContributors.length > 0 &&
    drillContributors.every((c) => selectedLineIds.has(c.lineId));

  useEffect(() => {
    if (drill?.partyName) {
      setSelectedLineIds(new Set(drillContributors.map((c) => c.lineId)));
      return;
    }
    setSelectedLineIds(new Set());
  }, [drill?.layer, drill?.categoryKey, drill?.week, drill?.partyName, groupByCompany, drillContributors]);

  function selectCompany(partyName: string) {
    const ids = drillContributors
      .filter((c) => c.partyName === partyName)
      .map((c) => c.lineId);
    setSelectedLineIds(new Set(ids));
  }

  /** Select all of a company if not fully selected; otherwise clear that company. */
  function toggleCompany(partyName: string) {
    const ids = drillContributors
      .filter((c) => c.partyName === partyName)
      .map((c) => c.lineId);
    if (ids.length === 0) return;
    const fullySelected = ids.every((id) => selectedLineIds.has(id));
    setSelectedLineIds((prev) => {
      const next = new Set(prev);
      if (fullySelected) {
        for (const id of ids) next.delete(id);
      } else {
        for (const id of ids) next.add(id);
      }
      return next;
    });
  }

  function selectAllInCell() {
    setSelectedLineIds(new Set(drillContributors.map((c) => c.lineId)));
  }

  function clearSelection() {
    setSelectedLineIds(new Set());
  }

  function toggleSelectAllInCell() {
    if (allDrillSelected) clearSelection();
    else selectAllInCell();
  }

  /** All movable invoices for parties in a category (every week) — companies cannot be split. */
  function partyLinesAcrossWeeks(
    layerId: CashflowLayer,
    categoryKey: string,
    partyNames: Iterable<string>,
  ): MoveLine[] {
    const wanted = new Set(partyNames);
    if (wanted.size === 0) return [];
    const sheet = sheets[layerId];
    if (!sheet) return [];
    return (sheet.contributors ?? [])
      .filter(
        (c) =>
          c.categoryKey === categoryKey &&
          wanted.has(c.partyName) &&
          isMovableInvoice(c) &&
          c.amount !== 0,
      )
      .map((c) => ({
        lineId: c.lineId,
        amount: c.amount,
        label: `${c.partyName} · ${c.invoiceNumber}`,
        week: c.week,
        partyName: c.partyName,
      }));
  }

  /** One-click assign: selected companies → target week (whole company, all weeks). */
  function moveSelectionToWeek(toWeek: number) {
    if (!tableEditing || !drill || drill.layer !== "adjusted") return;
    if (!drill || busy) return;
    if (selectedLineIds.size === 0) {
      setUpdateMessage("Select companies → click a week.");
      return;
    }
    const partyNames = new Set(
      drillContributors
        .filter((c) => selectedLineIds.has(c.lineId))
        .map((c) => c.partyName),
    );
    const lines = partyLinesAcrossWeeks(drill.layer, drill.categoryKey, partyNames);
    if (lines.length === 0) return;
    void moveLines(
      { categoryKey: drill.categoryKey, fromWeek: drill.week, lines },
      toWeek,
    );
  }

  /** Always toggle a single invoice line (company headers use toggleCompany). */
  function toggleSelectLine(contributor: CashflowContributorDto) {
    setSelectedLineIds((prev) => {
      const next = new Set(prev);
      if (next.has(contributor.lineId)) next.delete(contributor.lineId);
      else next.add(contributor.lineId);
      return next;
    });
  }

  function linesForDrag(seed: CashflowContributorDto): MoveLine[] {
    const parties = new Set<string>();
    if (groupByCompany) {
      parties.add(seed.partyName);
    } else if (selectedLineIds.size > 0 && selectedLineIds.has(seed.lineId)) {
      for (const c of drillContributors) {
        if (selectedLineIds.has(c.lineId)) parties.add(c.partyName);
      }
    } else {
      parties.add(seed.partyName);
    }
    if (!drill) {
      return [
        {
          lineId: seed.lineId,
          amount: seed.amount,
          label: `${seed.partyName} · ${seed.invoiceNumber}`,
          week: seed.week,
          partyName: seed.partyName,
        },
      ];
    }
    return partyLinesAcrossWeeks(drill.layer, drill.categoryKey, parties);
  }

  /** Toggle edit mode on Adjusted Forecast A (borders, grips, drag / type). */
  function toggleTableEditing() {
    setTableEditing((prev) => {
      const next = !prev;
      if (!next) {
        endDrag();
        setPlanEdit(null);
        setAddManual(null);
      } else {
        // Ensure Forecast A is visible while editing.
        updatePrefs((p) => ({
          ...p,
          visibleLayers: { ...p.visibleLayers, adjusted: true },
        }));
        setUpdateMessage("Edit table — drag invoices or click typed cells on Combined forecast.");
      }
      return next;
    });
  }

  /** Pull source data: BC when connected, otherwise choose the original CSV/Excel file. */
  async function pullFile() {
    setError(null);
    setUpdateMessage(null);
    setBusy(true);
    try {
      const status = await api.dataSourceStatus();
      setSourceStatus(status);
      setSourceLoaded(true);
      const active = status.activeSource ?? "";
      const useBc =
        active === "BusinessCentral" ||
        (status.bcConnected && active !== "ExcelUpload" && active !== "PaymentHistoryCsv");
      if (useBc) {
        const batch = await api.importBc();
        notifyForecastRun();
        setLoading(true);
        await refreshSource();
        await load();
        setUpdateMessage(
          `Pull file — Business Central: ${batch.salesInvoiceCount} AR, ${batch.purchaseInvoiceCount} AP.`,
        );
        return;
      }
      // Browser cannot re-read the last path — user picks the original file again.
      pullFileRef.current?.click();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Pull file failed");
    } finally {
      setBusy(false);
    }
  }

  async function onPullFileChosen(file: File | null) {
    if (!file) return;
    const kind = uploadedPushKind(file.name);
    setBusy(true);
    setError(null);
    setUpdateMessage(null);
    try {
      if (kind === "xlsx") {
        const ar = await api.commitExcel("ar", file);
        let apCount = 0;
        try {
          const ap = await api.commitExcel("ap", file);
          apCount = ap.purchaseInvoiceCount;
        } catch {
          // Workbook may be AR-only.
        }
        notifyForecastRun();
        setLoading(true);
        await refreshSource();
        await load();
        setUpdateMessage(
          `Pull file — ${file.name}: ${ar.salesInvoiceCount} AR, ${apCount} AP.`,
        );
      } else if (kind === "csv") {
        const batch = await api.commitPaymentCsv(file, 400, "both", "all");
        notifyForecastRun();
        setLoading(true);
        await refreshSource();
        await load();
        setUpdateMessage(
          `Pull file — ${file.name}: ${batch.salesInvoiceCount} AR, ${batch.purchaseInvoiceCount} AP.`,
        );
      } else {
        setError("Choose a .csv or .xlsx file to pull.");
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : "Pull file failed");
    } finally {
      setBusy(false);
      if (pullFileRef.current) pullFileRef.current.value = "";
    }
  }

  async function moveLines(payload: MovePayload, toWeek: number) {
    const toMove = payload.lines.filter((l) => l.week !== toWeek);
    if (toMove.length === 0) return;
    setBusy(true);
    setError(null);
    try {
      for (const line of toMove) {
        await api.createAdjustment(
          line.lineId,
          line.amount,
          `Moved W${line.week}→W${toWeek}`,
          toWeek,
        );
      }
      // Keep the invoice drawer open so you can keep placing more items.
      const parties = new Set(toMove.map((l) => l.partyName));
      setUpdateMessage(
        parties.size === 1
          ? `Moved ${[...parties][0]} (${toMove.length} invoice${toMove.length === 1 ? "" : "s"}) to W${toWeek}.`
          : `Moved ${parties.size} companies (${toMove.length} invoices) to W${toWeek}.`,
      );
      setSelectedLineIds(new Set());
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Move failed");
    } finally {
      setBusy(false);
      setDragging(null);
      setDropTarget(null);
      dragPayloadRef.current = null;
    }
  }

  async function submitAdjust() {
    if (!adjustLineId) return;
    const amount = Number(newAmount);
    if (!Number.isFinite(amount) || !reason.trim()) {
      setError("Amount and reason are required.");
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api.createAdjustment(adjustLineId, amount, reason.trim(), adjustWeek);
      setAdjustLineId(null);
      setNewAmount("");
      setReason("");
      setLoading(true);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Adjustment failed");
    } finally {
      setBusy(false);
    }
  }

  function openPlanEdit(
    layer: CashflowLayer,
    categoryKey: string,
    label: string,
    week: number,
    currentAmount: number,
    manualName?: string,
  ) {
    setPlanEdit({ categoryKey, label, week, layer, currentAmount, manualName });
    setPlanAmount(currentAmount !== 0 ? String(currentAmount) : "");
    setPlanRepeatWeekly(false);
  }

  function openAddManual(layer: CashflowLayer, categoryKey: string) {
    setAddManual({ layer, categoryKey });
    setAddManualCategory(categoryKey);
    setAddManualName("");
    setAddManualWeek(1);
    setAddManualAmount("");
  }

  async function submitAddManual() {
    if (!addManual) return;
    const name = addManualName.trim();
    if (!name) {
      setError("Enter a name for the payment row.");
      return;
    }
    const amountRaw = addManualAmount.trim();
    const amount = amountRaw === "" ? 0 : Number(amountRaw);
    if (!Number.isFinite(amount) || amount < 0) {
      setError("Enter a valid amount (or leave blank).");
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api.createNamedManualLine({
        lineItemKey: addManualCategory,
        name,
        weekNumber: amount > 0 ? addManualWeek : 1,
        amount: amount > 0 ? amount : 0,
      });
      setUpdateMessage(`Added manual row “${name}”. Click week cells to enter amounts.`);
      setAddManual(null);
      setExpandedCategories((prev) => {
        const next = new Set(prev);
        next.add(`${addManual.layer}:${addManualCategory}`);
        return next;
      });
      notifyForecastRun();
      setLoading(true);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not add manual row");
    } finally {
      setBusy(false);
    }
  }

  async function removeNamedManual(lineItemKey: string, name: string) {
    const label = name.trim();
    if (!label) return;
    if (
      !window.confirm(
        `Remove “${label}” from this cashflow? Week amounts on this named row will be cleared.`,
      )
    ) {
      return;
    }
    setBusy(true);
    setError(null);
    try {
      await api.removeNamedManualLine(lineItemKey, label);
      setPlanEdit(null);
      setUpdateMessage(`Removed manual row “${label}”.`);
      notifyForecastRun();
      setLoading(true);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not remove manual row");
    } finally {
      setBusy(false);
    }
  }

  async function submitPlan() {
    if (!planEdit) return;
    const amount = Number(planAmount);
    if (!Number.isFinite(amount) || amount < 0) {
      setError("Enter a valid amount (0 clears).");
      return;
    }
    setBusy(true);
    setError(null);
    try {
      if (planEdit.manualName) {
        const weeks = planRepeatWeekly
          ? Array.from({ length: 13 }, (_, i) => i + 1)
          : [planEdit.week];
        for (const week of weeks) {
          await api.upsertNamedManualCell({
            lineItemKey: planEdit.categoryKey,
            name: planEdit.manualName,
            weekNumber: week,
            amount,
          });
        }
        setUpdateMessage(
          amount === 0
            ? `Cleared ${planEdit.manualName} W${planEdit.week}.`
            : planRepeatWeekly
              ? `Set ${planEdit.manualName} to ${formatAud(amount)} every week.`
              : `Set ${planEdit.manualName} W${planEdit.week} to ${formatAud(amount)}.`,
        );
      } else {
        // Recurring / planned amounts always write the Recurring sheet (feeds Recurring layer → C/D).
        await api.setRecurring({
          lineItemKey: planEdit.categoryKey,
          amount,
          week: planRepeatWeekly ? undefined : planEdit.week,
          repeatWeekly: planRepeatWeekly,
        });
        setUpdateMessage(
          amount === 0
            ? `Cleared recurring ${planEdit.label}.`
            : planRepeatWeekly
              ? `Set recurring ${planEdit.label} to ${formatAud(amount)} every week.`
              : `Set recurring ${planEdit.label} W${planEdit.week} to ${formatAud(amount)}.`,
        );
      }
      setPlanEdit(null);
      notifyForecastRun();
      setLoading(true);
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Could not save amount");
    } finally {
      setBusy(false);
    }
  }

  function downloadBlob(blob: Blob, fileName: string) {
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    a.click();
    URL.revokeObjectURL(url);
  }

  /** Overwrite via Save dialog (same name), or download with the original name. */
  async function savePushResult(
    blob: Blob,
    originalName: string,
  ): Promise<"rewrote" | "saved" | "cancelled"> {
    if (canSaveLocalFiles()) {
      const result = await saveOverLocalFile(blob, originalName);
      if (result === "rewrote") return "rewrote";
      if (result === "cancelled") return "cancelled";
    }
    downloadBlob(blob, originalName);
    return "saved";
  }

  function needsCsvSide(side: "ar" | "ap") {
    if (!sourceStatus) return false;
    if (side === "ar")
      return Boolean(sourceStatus.csvArFileName) || sourceStatus.csvArCount > 0;
    return Boolean(sourceStatus.csvApFileName) || sourceStatus.csvApCount > 0;
  }

  function choosePushCsv(side: "ar" | "ap") {
    if (side === "ar") pushArFileRef.current?.click();
    else pushApFileRef.current?.click();
  }

  function choosePushExcel() {
    updateFileRef.current?.click();
  }

  async function onPushExcelFile(file: File | null) {
    if (!file) return;
    if (uploadedPushKind(file.name) !== "xlsx") {
      setError("Data source is Excel. Choose your .xlsx workbook.");
      if (updateFileRef.current) updateFileRef.current.value = "";
      return;
    }

    setBusy(true);
    setError(null);
    setUpdateMessage(null);
    try {
      const { blob, rowsUpdated } = await api.pushSpreadsheet(file, scenario);
      const mode = await savePushResult(blob, file.name);
      if (mode === "cancelled") {
        setUpdateMessage("Push cancelled — workbook was not overwritten.");
        return;
      }
      setUpdateMessage(
        mode === "rewrote"
          ? `Rewrote ${file.name} (${rowsUpdated} row(s): invoice match + Cashflow/Actuals).`
          : `Saved ${file.name} (${rowsUpdated} row(s): invoice match + Cashflow/Actuals).`,
      );
      setPushConfirmOpen(false);
      setPushConfirmed(false);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Push failed");
    } finally {
      setBusy(false);
      if (updateFileRef.current) updateFileRef.current.value = "";
    }
  }

  async function onPushCsvPair() {
    const wantAr = needsCsvSide("ar");
    const wantAp = needsCsvSide("ap");
    // Legacy single-file status with both counts: still push whichever files the user chose.
    const arFile = pushArFile;
    const apFile = pushApFile;
    if (wantAr && !arFile && wantAp && !apFile) {
      setError("Choose the AR CSV and the AP CSV.");
      return;
    }
    if (wantAr && !arFile && !wantAp) {
      setError(
        `Choose the AR CSV${sourceStatus?.csvArFileName ? ` (${sourceStatus.csvArFileName})` : ""}.`,
      );
      return;
    }
    if (wantAp && !apFile && !wantAr) {
      setError(
        `Choose the AP CSV${sourceStatus?.csvApFileName ? ` (${sourceStatus.csvApFileName})` : ""}.`,
      );
      return;
    }
    if (!arFile && !apFile) {
      setError("Choose the AR and/or AP CSV files to push into.");
      return;
    }
    if (arFile && uploadedPushKind(arFile.name) !== "csv") {
      setError("AR file must be a .csv.");
      return;
    }
    if (apFile && uploadedPushKind(apFile.name) !== "csv") {
      setError("AP file must be a .csv.");
      return;
    }

    setBusy(true);
    setError(null);
    setUpdateMessage(null);
    try {
      const parts: string[] = [];
      let rewrote = 0;
      let cancelled = 0;
      if (arFile) {
        const { blob, rowsUpdated } = await api.pushSpreadsheet(arFile, scenario, "ar");
        const mode = await savePushResult(blob, arFile.name);
        if (mode === "rewrote") rewrote += 1;
        if (mode === "cancelled") cancelled += 1;
        else parts.push(`AR ${rowsUpdated} matched in ${arFile.name}`);
      }
      if (apFile) {
        const { blob, rowsUpdated } = await api.pushSpreadsheet(apFile, scenario, "ap");
        const mode = await savePushResult(blob, apFile.name);
        if (mode === "rewrote") rewrote += 1;
        if (mode === "cancelled") cancelled += 1;
        else parts.push(`AP ${rowsUpdated} matched in ${apFile.name}`);
      }
      if (parts.length === 0) {
        setUpdateMessage("Push cancelled — CSV files were not overwritten.");
        return;
      }
      const how =
        rewrote === parts.length
          ? "Rewrote the chosen file(s)"
          : rewrote > 0
            ? "Rewrote some files; others saved under the same name"
            : "Saved under the same file name(s)";
      setUpdateMessage(
        `${how}: ${parts.join(" · ")}.` +
          (cancelled ? ` (${cancelled} save cancelled.)` : "") +
          ` In the save dialog, pick the same file and confirm Replace.`,
      );
      setPushConfirmOpen(false);
      setPushConfirmed(false);
      setPushArFile(null);
      setPushApFile(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Push failed");
    } finally {
      setBusy(false);
      if (pushArFileRef.current) pushArFileRef.current.value = "";
      if (pushApFileRef.current) pushApFileRef.current.value = "";
    }
  }

  function movableLinesForCell(
    layerId: CashflowLayer,
    categoryKey: string,
    week: number,
    partyName?: string,
  ): MoveLine[] {
    const cellParties = new Set(
      (contributorsByLayerCell.get(`${layerId}:${categoryKey}:${week}`) ?? [])
        .filter(isMovableInvoice)
        .filter((c) => (partyName ? c.partyName === partyName : true))
        .map((c) => c.partyName),
    );
    // Pull the whole company across all weeks — never leave a split behind.
    return partyLinesAcrossWeeks(layerId, categoryKey, cellParties);
  }

  function ghostLabel(payload: MovePayload) {
    if (payload.lines.length === 1) return payload.lines[0].label;
    return `${payload.lines.length} invoices · ${formatAud(payload.lines.reduce((s, l) => s + l.amount, 0))}`;
  }

  function canDrop(categoryKey: string, week: number, payload: MovePayload | null) {
    return Boolean(
      tableEditing &&
        payload &&
        payload.categoryKey === categoryKey &&
        !busy &&
        payload.lines.some((l) => l.week !== week),
    );
  }

  function setDropTargetBoth(next: { categoryKey: string; week: number } | null) {
    dropTargetRef.current = next;
    setDropTarget(next);
    setDropWeek(next?.week ?? null);
  }

  function endDrag() {
    pointerDragRef.current = null;
    setDragging(null);
    setDropTargetBoth(null);
    setDropWeek(null);
    setDragGhost(null);
    dragPayloadRef.current = null;
    window.setTimeout(() => {
      didDragRef.current = false;
    }, 0);
  }

  function onCellPointerDown(
    layerId: CashflowLayer,
    categoryKey: string,
    week: number,
    e: React.PointerEvent<HTMLButtonElement>,
    partyName?: string,
  ) {
    if (e.button !== 0 || busy) return;
    const lines = movableLinesForCell(layerId, categoryKey, week, partyName);
    if (lines.length === 0) return;
    const payload: MovePayload = { categoryKey, fromWeek: week, lines };
    pointerDragRef.current = {
      pointerId: e.pointerId,
      startX: e.clientX,
      startY: e.clientY,
      armed: false,
      payload,
    };
    e.currentTarget.setPointerCapture(e.pointerId);
  }

  function onCellPointerMove(e: React.PointerEvent<HTMLButtonElement>) {
    const state = pointerDragRef.current;
    if (!state || state.pointerId !== e.pointerId) return;

    const dist = Math.hypot(e.clientX - state.startX, e.clientY - state.startY);
    if (!state.armed) {
      if (dist < 8) return;
      state.armed = true;
      didDragRef.current = true;
      dragPayloadRef.current = state.payload;
      setDragging(state.payload);
    }

    setDragGhost({
      x: e.clientX,
      y: e.clientY,
      label: ghostLabel(state.payload),
    });

    const under = document.elementFromPoint(e.clientX, e.clientY);
    const dropEl = under?.closest("[data-cashflow-drop]") as HTMLElement | null;
    if (!dropEl?.dataset.cashflowDrop) {
      setDropTargetBoth(null);
      return;
    }
    const [ck, weekRaw] = dropEl.dataset.cashflowDrop.split(":");
    const week = Number(weekRaw);
    if (!ck || !Number.isFinite(week) || !canDrop(ck, week, state.payload)) {
      setDropTargetBoth(null);
      return;
    }
    setDropTargetBoth({ categoryKey: ck, week });
  }

  function onCellPointerUp(e: React.PointerEvent<HTMLButtonElement>) {
    const state = pointerDragRef.current;
    if (!state || state.pointerId !== e.pointerId) return;
    try {
      e.currentTarget.releasePointerCapture(e.pointerId);
    } catch {
      // already released
    }
    const payload = state.payload;
    const target = dropTargetRef.current;
    const armed = state.armed;
    if (armed && target && canDrop(target.categoryKey, target.week, payload)) {
      endDrag();
      void moveLines(payload, target.week);
      return;
    }
    endDrag();
  }

  function onCellPointerCancel(e: React.PointerEvent<HTMLButtonElement>) {
    const state = pointerDragRef.current;
    if (!state || state.pointerId !== e.pointerId) return;
    endDrag();
  }

  /** Drawer / HTML5 fallback for invoice-list drags. */
  function startGroupedLineDrag(contributor: CashflowContributorDto, e: React.DragEvent) {
    if (!tableEditing || drill?.layer !== "adjusted") {
      e.preventDefault();
      return;
    }
    if (groupByCompany) selectCompany(contributor.partyName);
    else if (!selectedLineIds.has(contributor.lineId)) {
      setSelectedLineIds(new Set([contributor.lineId]));
    }
    const lines = linesForDrag(contributor);
    const payload: MovePayload = {
      categoryKey: contributor.categoryKey,
      fromWeek: contributor.week,
      lines,
    };
    didDragRef.current = true;
    dragPayloadRef.current = payload;
    setDragging(payload);
    e.dataTransfer.effectAllowed = "move";
    e.dataTransfer.setData(DND_MIME, JSON.stringify(payload));
    e.dataTransfer.setData(
      "text/plain",
      lines.length === 1 ? lines[0].label : `${lines.length} payments`,
    );
  }

  function onCellDragOver(categoryKey: string, week: number, e: React.DragEvent) {
    const payload = dragPayloadRef.current ?? parsePayload(e.dataTransfer.getData(DND_MIME));
    if (!canDrop(categoryKey, week, payload)) return;
    e.preventDefault();
    e.dataTransfer.dropEffect = "move";
    setDropTargetBoth({ categoryKey, week });
  }

  function onCellDrop(categoryKey: string, week: number, e: React.DragEvent) {
    e.preventDefault();
    const payload =
      dragPayloadRef.current ??
      parsePayload(e.dataTransfer.getData(DND_MIME)) ??
      parsePayload(e.dataTransfer.getData("text/plain"));
    setDropTargetBoth(null);
    setDragging(null);
    if (!canDrop(categoryKey, week, payload) || !payload) return;
    void moveLines(payload, week);
  }

  const pushKind = activePushKind(sourceStatus);
  const csvArLabel = sourceStatus?.csvArFileName ?? "AR CSV";
  const csvApLabel = sourceStatus?.csvApFileName ?? "AP CSV";
  const csvLabel =
    sourceStatus?.csvArFileName || sourceStatus?.csvApFileName
      ? [
          sourceStatus.csvArFileName ? `AR · ${sourceStatus.csvArFileName}` : null,
          sourceStatus.csvApFileName ? `AP · ${sourceStatus.csvApFileName}` : null,
        ]
          .filter(Boolean)
          .join(" · ")
      : sourceStatus?.csvFileName
        ? `CSV · ${sourceStatus.csvFileName}`
        : "CSV";
  const wantPushAr = needsCsvSide("ar") || (!needsCsvSide("ar") && !needsCsvSide("ap"));
  const wantPushAp = needsCsvSide("ap") || (!needsCsvSide("ar") && !needsCsvSide("ap"));
  const csvPushReady =
    pushConfirmed &&
    (!wantPushAr || !!pushArFile) &&
    (!wantPushAp || !!pushApFile) &&
    (!!pushArFile || !!pushApFile);

  return (
    <div className="flex min-h-[calc(100dvh-5.5rem)] flex-col gap-3">
      <div className="[&>div]:mb-2">
        <PageHeader
          title="13-week cashflow"
          description="Combined (Excel C = A+B) + Rolling (Excel D) · Hover or click a cell for its formula · Pull/Push file"
          actions={
            <>
              <Button
                onClick={toggleTableEditing}
                disabled={busy}
                variant={tableEditing ? "secondary" : "primary"}
                title={
                  tableEditing
                    ? "Finish editing Combined forecast"
                    : "Edit Combined forecast — drag invoices, type planned amounts"
                }
                className={
                  tableEditing
                    ? "border-[rgba(199,166,94,0.7)] bg-[rgba(199,166,94,0.18)] text-foreground ring-1 ring-[rgba(199,166,94,0.45)]"
                    : undefined
                }
              >
                <Pencil className="h-3.5 w-3.5" aria-hidden />
                {tableEditing ? "Done editing" : "Edit table"}
              </Button>
              <Button
                variant="secondary"
                disabled={busy}
                title="Rename, hide, or add payment/receipt categories (Sundry, Payroll, Rent…)"
                onClick={() => setCategoriesOpen(true)}
              >
                Edit categories
              </Button>
              <Button
                variant="secondary"
                onClick={() => void pullFile()}
                disabled={busy}
                title="Pull AR/AP from Business Central or choose the original CSV/Excel file"
              >
                Pull file
              </Button>
              <Button
                variant="secondary"
                disabled={busy || !hasAnySheet}
                title="Push the current schedule back into your original CSV or Excel file"
                onClick={() => {
                  setPushConfirmOpen(true);
                  setPushConfirmed(false);
                  setPushArFile(null);
                  setPushApFile(null);
                  void refreshSource();
                }}
              >
                Push data
              </Button>
              <input
                ref={pullFileRef}
                type="file"
                accept=".csv,.txt,.xlsx,text/csv,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                className="hidden"
                onChange={(e) => void onPullFileChosen(e.target.files?.[0] ?? null)}
              />
              <input
                ref={updateFileRef}
                type="file"
                accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                className="hidden"
                onChange={(e) => void onPushExcelFile(e.target.files?.[0] ?? null)}
              />
              <input
                ref={pushArFileRef}
                type="file"
                accept=".csv,.txt,text/csv"
                className="hidden"
                onChange={(e) => setPushArFile(e.target.files?.[0] ?? null)}
              />
              <input
                ref={pushApFileRef}
                type="file"
                accept=".csv,.txt,text/csv"
                className="hidden"
                onChange={(e) => setPushApFile(e.target.files?.[0] ?? null)}
              />
            </>
          }
        />
      </div>

      <ViewControlsBar>
        <ControlGroup label="Views">
          {layers.map((l) => (
            <ControlChip
              key={l.id}
              active={prefs.visibleLayers[l.id] !== false}
              onClick={() => toggleLayer(l.id)}
            >
              {l.label}
            </ControlChip>
          ))}
        </ControlGroup>
      </ViewControlsBar>

      {dragging ? (
        <p className="rounded-md border border-accent/30 bg-accent-soft px-3 py-1.5 text-sm text-accent">
          Dragging {dragging.lines.length} payment{dragging.lines.length === 1 ? "" : "s"} from W
          {dragging.fromWeek}
          {dropWeek != null ? ` → highlight Week ${dropWeek}` : ""} — drop on another week in the
          same category.
        </p>
      ) : null}
      {dragGhost ? (
        <div
          aria-hidden
          className="pointer-events-none fixed z-[80] -translate-x-2 -translate-y-2 rounded-md bg-accent px-2.5 py-1.5 text-xs font-medium text-white shadow-glow"
          style={{ left: dragGhost.x, top: dragGhost.y }}
        >
          {dragGhost.label}
        </div>
      ) : null}

      {error ? <ErrorState message={error} /> : null}
      {updateMessage ? <p className="text-sm text-emerald-700">{updateMessage}</p> : null}
      {loading ? <LoadingState /> : null}
      {!loading && !hasAnySheet ? (
        <Panel>
          <EmptyState
            title="No cashflow yet"
            detail="Import AR/AP on Data Sources, then open Edit table on Forecast A."
          />
          <div className="flex flex-wrap justify-center gap-2 px-6 pb-8">
            <Link
              href="/data-sources"
              className="rounded-md bg-accent px-3 py-1.5 text-sm font-medium text-white hover:opacity-90"
            >
              Open Data Sources
            </Link>
            <Link
              href="/setup"
              className="rounded-md border border-border bg-surface-2 px-3 py-1.5 text-sm text-foreground hover:bg-surface"
            >
              Setup
            </Link>
            <Link
              href="/recurring"
              className="rounded-md border border-border bg-surface-2 px-3 py-1.5 text-sm text-foreground hover:bg-surface"
            >
              Recurring
            </Link>
          </div>
        </Panel>
      ) : null}

      {layers.map((layerMeta) => {
        if (!prefs.visibleLayers[layerMeta.id]) return null;
        const sheet = sheets[layerMeta.id];
        if (!sheet) return null;
        const editingThisLayer = layerMeta.id === "adjusted" && tableEditing;
        return (
          <Panel
            key={layerMeta.id}
            className={cn(
              "flex flex-col overflow-hidden p-0",
              editingThisLayer &&
                "ring-2 ring-[rgba(199,166,94,0.55)] ring-offset-2 ring-offset-[var(--background,transparent)]",
            )}
          >
            <div
              className={cn(
                "flex flex-col gap-1 border-b px-3 py-2 sm:flex-row sm:items-start sm:justify-between sm:gap-3",
                editingThisLayer
                  ? "border-[rgba(199,166,94,0.45)] bg-[rgba(199,166,94,0.12)]"
                  : "border-border bg-surface",
              )}
            >
              <div className="min-w-0">
                <h2 className="flex flex-wrap items-center gap-2 text-sm font-semibold text-foreground">
                  {layerMeta.label}
                  {editingThisLayer ? (
                    <span className="inline-flex items-center gap-1 rounded-sm border border-[rgba(199,166,94,0.65)] bg-[rgba(199,166,94,0.2)] px-1.5 py-0.5 text-[10px] font-medium text-foreground">
                      <Pencil className="h-2.5 w-2.5 text-[var(--gold)]" aria-hidden />
                      Editing
                    </span>
                  ) : null}
                </h2>
                <p className="text-[11px] text-muted [overflow-wrap:anywhere]">
                  {setup?.businessName ?? "Business"} · Currency: {setup?.currency ?? "AUD"} · As of{" "}
                  {formatDate(sheet.asOfDate)} · Opening {formatAud(sheet.openingCash)}
                </p>
              </div>
              <div className="max-w-none pt-0.5 text-[10px] leading-snug text-muted/70 sm:max-w-[14rem] sm:shrink-0 sm:text-right">
                <p title={`Formula for ${layerMeta.label}`}>
                  {editingThisLayer
                    ? "Edit mode — drag grips move invoices · gold cells are typed amounts"
                    : layerMeta.formula}
                </p>
                {layerMeta.href && layerMeta.hrefLabel ? (
                  <Link
                    href={layerMeta.href}
                    className="mt-0.5 inline-block text-accent underline-offset-2 hover:underline"
                  >
                    {layerMeta.hrefLabel} →
                  </Link>
                ) : null}
              </div>
            </div>
            <p className="border-b border-border bg-surface px-3 py-1 text-[10px] text-muted sm:hidden">
              Swipe sideways for W1–W13 and Total
            </p>
            <div className="scroll-x-touch">
              <div
                className={cn(
                  WEEK_GRID,
                  "border-b-2 border-[rgba(24,40,91,0.22)] bg-surface text-[11px]",
                )}
                role="row"
              >
                <div className="sticky left-0 z-[2] border-r border-[rgba(24,40,91,0.18)] bg-surface px-2 py-2 font-medium">
                  Category
                </div>
                {sheet.weeks.map((w) => (
                  <div
                    key={w.week}
                    className={cn(
                      "border-r border-[rgba(24,40,91,0.14)] px-0.5 py-2 text-center font-medium",
                      dropWeek === w.week && "bg-accent/25 ring-2 ring-inset ring-accent",
                    )}
                    title={weekHeaderDate(w.periodEnd)}
                  >
                    <div>W{w.week}</div>
                    <div className="truncate text-[9px] font-normal leading-tight text-muted">
                      {weekHeaderDate(w.periodEnd)}
                    </div>
                  </div>
                ))}
                <div className="border-r border-[rgba(24,40,91,0.18)] bg-[rgba(24,40,91,0.04)] px-0.5 py-2 text-center font-medium">
                  <div>Total</div>
                  <div className="truncate text-[9px] font-normal leading-tight text-muted">
                    W1–W13
                  </div>
                </div>
              </div>

              {sheet.rows.map((row) => {
                const manualChildren = namedByCategory.get(row.categoryKey) ?? [];
                const canExpand = canExpandCategory(
                  layerMeta.id,
                  row.categoryKey,
                  manualChildren.length > 0,
                );
                const availablePartyRows = canExpand
                  ? (partyRowsByLayerCategory.get(`${layerMeta.id}:${row.categoryKey}`) ?? [])
                  : [];
                // Named + rows only under AR/AP-style categories (not every payroll/rent line).
                const canAddManual =
                  editingThisLayer && EXPANDABLE_CATEGORY_KEYS.has(row.categoryKey);
                // Rolling B is always view-only; Forecast A only editable while Edit table is on.
                const layerReadOnly = layerMeta.id === "rolling" || !editingThisLayer;
                const expandable =
                  availablePartyRows.length > 0 ||
                  (canAddManual && EXPANDABLE_CATEGORY_KEYS.has(row.categoryKey));
                const expanded = expandable && isExpanded(layerMeta.id, row.categoryKey);
                const partyRows = expanded ? availablePartyRows : [];
                return (
                  <Fragment key={`${layerMeta.id}-${row.categoryKey}`}>
                    <div
                      className={cn(
                        WEEK_GRID,
                        "border-b border-[rgba(24,40,91,0.16)] text-[11px]",
                        rowTone(row),
                      )}
                      role="row"
                    >
                      {expandable ? (
                        <div className="sticky left-0 z-[1] flex w-full items-center gap-0.5 border-r border-[rgba(24,40,91,0.16)] bg-surface leading-tight">
                          <button
                            type="button"
                            onClick={() => toggleExpanded(layerMeta.id, row.categoryKey)}
                            className="flex min-w-0 flex-1 items-center gap-1 truncate px-2 py-1.5 text-left hover:bg-surface-2"
                            title={
                              expanded
                                ? `${row.label} · click to collapse`
                                : `${row.label} · click to expand parties`
                            }
                            aria-expanded={expanded}
                          >
                            {expanded ? (
                              <ChevronDown
                                className="h-3.5 w-3.5 shrink-0 text-muted"
                                aria-hidden
                              />
                            ) : (
                              <ChevronRight
                                className="h-3.5 w-3.5 shrink-0 text-muted"
                                aria-hidden
                              />
                            )}
                            <span className="truncate">{row.label}</span>
                          </button>
                          {canAddManual ? (
                            <button
                              type="button"
                              className="mr-1 shrink-0 rounded-sm p-1 text-muted hover:bg-surface-2 hover:text-accent"
                              title={`Add named row under ${row.label}`}
                              aria-label={`Add named row under ${row.label}`}
                              onClick={(e) => {
                                e.stopPropagation();
                                openAddManual(layerMeta.id, row.categoryKey);
                              }}
                            >
                              <Plus className="h-3.5 w-3.5" aria-hidden />
                            </button>
                          ) : null}
                        </div>
                      ) : (
                        <div
                          className="sticky left-0 z-[1] truncate border-r border-[rgba(24,40,91,0.16)] bg-surface px-2 py-1.5 leading-tight"
                          title={
                            row.isEditable && !layerReadOnly
                              ? PLANNED_CASH_KEYS.has(row.categoryKey)
                                ? `${row.label} · click a week to type an amount`
                                : `${row.label} · drag or click a week to move invoices`
                              : row.label
                          }
                        >
                          <span className="truncate">{row.label}</span>
                        </div>
                      )}
                      {row.weekAmounts.map((amt, i) => {
                        const week = i + 1;
                        // Typed planned lines edit only on Adjusted A. Rolling B is view-only.
                        const isPlanned =
                          !layerReadOnly &&
                          (layerMeta.id === "recurring" ||
                            (PLANNED_CASH_KEYS.has(row.categoryKey) &&
                              !EXPANDABLE_CATEGORY_KEYS.has(row.categoryKey)));
                        const editable = row.isEditable && !layerReadOnly;
                        const weekClosed = sheet.weekClosed?.[i] === true;
                        const actualsLocked = layerMeta.id === "rolling" && weekClosed;
                        const movableCount = (
                          contributorsByLayerCell.get(
                            `${layerMeta.id}:${row.categoryKey}:${week}`,
                          ) ?? []
                        ).filter(isMovableInvoice).length;
                        const canDrag =
                          !layerReadOnly &&
                          !isPlanned &&
                          !busy &&
                          !actualsLocked &&
                          movableCount > 0;
                        const isDrop =
                          dropTarget?.categoryKey === row.categoryKey && dropTarget.week === week;
                        const isSource =
                          dragging?.categoryKey === row.categoryKey && dragging.fromWeek === week;
                        const display =
                          amt === 0 &&
                          (row.isPlaceholder || row.kind === "Inflow" || row.kind === "Outflow")
                            ? "—"
                            : formatAud(amt);

                        const weekFormula = row.weekFormulas?.[i] ?? null;
                        const formulaTitle = cellFormulaTitle(
                          weekFormula,
                          amt === 0 ? "Click to see formula" : formatAud(amt),
                        );
                        const canOpenDrill = isFormulaKind(row.kind);

                        const openDrill = () => {
                          setDrillInspectId(null);
                          setGroupByCompany(true);
                          setDrill({
                            layer: layerMeta.id,
                            categoryKey: row.categoryKey,
                            label: row.label,
                            week,
                          });
                        };

                        // Expanded: hide parent totals so each column has one figure (on company rows).
                        // Still clickable to open the week breakdown (sum + customers).
                        if (expanded) {
                          return (
                            <button
                              key={`${layerMeta.id}-${row.categoryKey}-${week}`}
                              type="button"
                              data-cashflow-drop={
                                !isPlanned && editable ? `${row.categoryKey}:${week}` : undefined
                              }
                              className={cn(
                                "w-full border-r border-[rgba(24,40,91,0.12)] px-0.5 py-1.5 text-center text-muted transition hover:bg-accent-soft/40 hover:text-accent",
                                isDrop && "bg-accent/20",
                              )}
                              onDragOver={
                                editable && !isPlanned
                                  ? (e) => onCellDragOver(row.categoryKey, week, e)
                                  : undefined
                              }
                              onDragLeave={() => {
                                if (
                                  dropTarget?.categoryKey === row.categoryKey &&
                                  dropTarget.week === week
                                ) {
                                  setDropTargetBoth(null);
                                }
                              }}
                              onDrop={
                                editable && !isPlanned
                                  ? (e) => onCellDrop(row.categoryKey, week, e)
                                  : undefined
                              }
                              onClick={openDrill}
                              title={
                                weekFormula?.formula
                                  ? `${formulaTitle} · click for detail`
                                  : amt === 0
                                    ? "Click to open this week"
                                    : `${formatAud(amt)} · click to see customers`
                              }
                            >
                              —
                            </button>
                          );
                        }

                        if (!editable) {
                          // Rolling (Excel D) Basis row: labels only (Actual / Forecast), not $0/$1.
                          if (row.kind === "Basis") {
                            // Prefer closed-week flags; if none closed yet, W1 = Actual.
                            const label =
                              sheet.weekClosed?.some(Boolean)
                                ? sheet.weekClosed[i]
                                  ? "Actual"
                                  : "Forecast"
                                : week === 1
                                  ? "Actual"
                                  : "Forecast";
                            return (
                              <div
                                key={`${layerMeta.id}-${row.categoryKey}-${week}`}
                                className={cn(
                                  "border-r border-[rgba(24,40,91,0.12)] px-0.5 py-1.5 text-center text-[10px] font-medium",
                                  label === "Actual" ? "text-accent" : "text-muted",
                                )}
                                title={label}
                              >
                                {label}
                              </div>
                            );
                          }
                          // View mode / Rolling: click figures to open Excel-style formula + breakdown.
                          if (canOpenDrill) {
                            return (
                              <button
                                key={`${layerMeta.id}-${row.categoryKey}-${week}`}
                                type="button"
                                onClick={openDrill}
                                className={cn(
                                  "w-full border-r border-[rgba(24,40,91,0.12)] px-0.5 py-1.5 text-center tabular-nums text-muted/90 transition hover:bg-accent-soft/50 hover:text-foreground",
                                  amt === 0 && row.isPlaceholder && "text-muted",
                                  amt !== 0 && "font-medium text-foreground",
                                  dropWeek === week && "bg-accent/20",
                                  (row.kind === "Opening" ||
                                    row.kind === "Closing" ||
                                    row.kind === "Headroom" ||
                                    row.kind === "InflowTotal" ||
                                    row.kind === "OutflowTotal" ||
                                    row.kind === "Net") &&
                                    "font-semibold text-foreground",
                                  row.kind === "Closing" &&
                                    amt < 0 &&
                                    "bg-[rgba(155,59,53,0.1)] font-semibold text-danger",
                                )}
                                title={
                                  row.kind === "Closing" && amt < 0
                                    ? `${formulaTitle} · negative`
                                    : `${formulaTitle} · click for formula`
                                }
                              >
                                {display}
                              </button>
                            );
                          }
                          return (
                            <div
                              key={`${layerMeta.id}-${row.categoryKey}-${week}`}
                              className={cn(
                                "border-r border-[rgba(24,40,91,0.12)] px-0.5 py-1.5 text-center tabular-nums text-muted/90",
                                amt === 0 && row.isPlaceholder && "text-muted",
                                dropWeek === week && "bg-accent/20",
                              )}
                              title={amt === 0 ? undefined : formulaTitle}
                            >
                              {display}
                            </div>
                          );
                        }

                        return (
                          <div
                            key={`${layerMeta.id}-${row.categoryKey}-${week}`}
                            data-cashflow-drop={!isPlanned ? `${row.categoryKey}:${week}` : undefined}
                            className="min-w-0 border-r border-[rgba(24,40,91,0.12)] p-0.5"
                            onDragOver={(e) => onCellDragOver(row.categoryKey, week, e)}
                            onDragLeave={() => {
                              if (
                                dropTarget?.categoryKey === row.categoryKey &&
                                dropTarget.week === week
                              ) {
                                setDropTargetBoth(null);
                              }
                            }}
                            onDrop={(e) => onCellDrop(row.categoryKey, week, e)}
                          >
                            <button
                              type="button"
                              data-cashflow-drag={canDrag ? "true" : undefined}
                              onPointerDown={
                                canDrag
                                  ? (e) =>
                                      onCellPointerDown(layerMeta.id, row.categoryKey, week, e)
                                  : undefined
                              }
                              onPointerMove={canDrag ? onCellPointerMove : undefined}
                              onPointerUp={canDrag ? onCellPointerUp : undefined}
                              onPointerCancel={canDrag ? onCellPointerCancel : undefined}
                              onClick={() => {
                                if (didDragRef.current) return;
                                if (isPlanned) {
                                  openPlanEdit(
                                    layerMeta.id,
                                    row.categoryKey,
                                    row.label,
                                    week,
                                    amt,
                                  );
                                  return;
                                }
                                setDrillInspectId(null);
                                setDrill({
                                  layer: layerMeta.id,
                                  categoryKey: row.categoryKey,
                                  label: row.label,
                                  week,
                                });
                              }}
                              title={
                                isPlanned
                                  ? amt === 0
                                    ? "Click to enter a planned amount"
                                    : `${formulaTitle} · click to edit planned amount`
                                  : actualsLocked
                                    ? `${formulaTitle} · closed week (actuals) · click for detail`
                                    : canDrag
                                      ? `${formulaTitle} · press and drag to another week · click for invoices`
                                      : amt === 0
                                        ? `${formulaTitle} · drop payments here`
                                        : `${formulaTitle} · click for invoices`
                              }
                              className={cn(
                                "relative block w-full truncate rounded-sm border py-1 text-center tabular-nums transition select-none",
                                canDrag ? "pl-3.5 pr-0.5 touch-none" : "px-0.5",
                                isPlanned
                                  ? "border-[rgba(199,166,94,0.55)] bg-[rgba(199,166,94,0.1)] shadow-[inset_0_0_0_1px_rgba(199,166,94,0.18)]"
                                  : "border-[rgba(24,40,91,0.32)] bg-[rgba(24,40,91,0.05)] shadow-[inset_0_0_0_1px_rgba(255,255,255,0.65)]",
                                canDrag && "cursor-grab active:cursor-grabbing",
                                !canDrag && "cursor-pointer",
                                amt === 0 && "text-muted",
                                amt !== 0 && "bg-white font-medium text-foreground",
                                isPlanned && amt !== 0 && "border-[rgba(199,166,94,0.7)]",
                                !isPlanned && amt !== 0 && "border-[rgba(24,40,91,0.4)]",
                                isSource && "opacity-40 ring-1 ring-accent/40",
                                isDrop && "border-accent bg-accent-soft ring-2 ring-accent",
                                !isDrop &&
                                  !isSource &&
                                  (isPlanned
                                    ? "hover:border-[rgba(199,166,94,0.9)] hover:bg-[rgba(199,166,94,0.2)]"
                                    : "hover:border-accent/60 hover:bg-accent-soft/80"),
                              )}
                            >
                              {canDrag ? (
                                <GripVertical
                                  className="pointer-events-none absolute left-0.5 top-1/2 h-3 w-3 -translate-y-1/2 text-accent/50"
                                  aria-hidden
                                />
                              ) : null}
                              {amt === 0 ? "—" : formatAud(amt)}
                            </button>
                          </div>
                        );
                      })}
                      <div
                        className={cn(
                          "border-r border-[rgba(24,40,91,0.16)] bg-[rgba(24,40,91,0.03)] px-0.5 py-1.5 text-center tabular-nums font-medium",
                          row.kind === "Basis" && "text-muted",
                          (row.total ?? 0) === 0 &&
                            (row.isPlaceholder ||
                              row.kind === "Inflow" ||
                              row.kind === "Outflow") &&
                            "text-muted",
                          row.kind === "Closing" &&
                            (row.total ?? 0) < 0 &&
                            "bg-[rgba(155,59,53,0.1)] font-semibold text-danger",
                        )}
                        title={
                          row.kind === "Basis"
                            ? undefined
                            : `Total W1–W13 · ${formatAud(row.total ?? 0)}`
                        }
                      >
                        {row.kind === "Basis"
                          ? "—"
                          : (row.total ?? 0) === 0 &&
                              (row.isPlaceholder ||
                                row.kind === "Inflow" ||
                                row.kind === "Outflow")
                            ? "—"
                            : formatAud(row.total ?? 0)}
                      </div>
                    </div>

                    {partyRows.map((party) => (
                      <div
                        key={`${layerMeta.id}-${row.categoryKey}-${party.partyName}`}
                        className={cn(
                          WEEK_GRID,
                          "border-b border-[rgba(24,40,91,0.1)] bg-[rgba(24,40,91,0.02)] text-[10px] text-foreground",
                        )}
                        role="row"
                      >
                        <div
                          className={cn(
                            "sticky left-0 z-[1] flex items-center gap-0.5 border-r border-[rgba(24,40,91,0.16)] py-1 pl-7 pr-1 leading-tight text-muted",
                            party.isManual
                              ? "bg-[rgba(199,166,94,0.14)]"
                              : "bg-[rgba(199,166,94,0.08)]",
                          )}
                          title={
                            party.isManual
                              ? `${party.partyName} · manual · click week cells to type amounts`
                              : party.partyName
                          }
                        >
                          <span className="min-w-0 flex-1 truncate font-medium text-foreground">
                            {party.isManual ? (
                              <span className="inline-flex items-center gap-1">
                                {editingThisLayer ? (
                                  <Pencil
                                    className="h-2.5 w-2.5 shrink-0 text-[var(--gold)]"
                                    aria-hidden
                                  />
                                ) : null}
                                {party.partyName}
                              </span>
                            ) : (
                              party.partyName
                            )}
                          </span>
                          {party.isManual && editingThisLayer ? (
                            <button
                              type="button"
                              className="shrink-0 rounded-sm p-0.5 text-muted hover:bg-surface-2 hover:text-danger disabled:opacity-50"
                              title={`Remove “${party.partyName}”`}
                              aria-label={`Remove “${party.partyName}”`}
                              disabled={busy}
                              onClick={(e) => {
                                e.stopPropagation();
                                void removeNamedManual(row.categoryKey, party.partyName);
                              }}
                            >
                              <Trash2 className="h-3 w-3" aria-hidden />
                            </button>
                          ) : null}
                        </div>
                        {party.weekAmounts.map((amt, i) => {
                          const week = i + 1;
                          const weekClosed = sheet.weekClosed?.[i] === true;
                          const actualsLocked = layerMeta.id === "rolling" && weekClosed;
                          if (party.isManual) {
                            if (layerReadOnly) {
                              return (
                                <div
                                  key={`${layerMeta.id}-${row.categoryKey}-${party.partyName}-${week}`}
                                  className={cn(
                                    "border-r border-[rgba(24,40,91,0.1)] px-0.5 py-1 text-center tabular-nums text-muted/90",
                                    amt === 0 && "text-muted",
                                  )}
                                  title={
                                    amt === 0
                                      ? undefined
                                      : `${party.partyName} · ${formatAud(amt)} · edit on Adjusted A`
                                  }
                                >
                                  {amt === 0 ? "—" : formatAud(amt)}
                                </div>
                              );
                            }
                            return (
                              <div
                                key={`${layerMeta.id}-${row.categoryKey}-${party.partyName}-${week}`}
                                className="min-w-0 border-r border-[rgba(24,40,91,0.1)] p-0.5"
                              >
                                <button
                                  type="button"
                                  onClick={() =>
                                    openPlanEdit(
                                      layerMeta.id,
                                      row.categoryKey,
                                      party.partyName,
                                      week,
                                      amt,
                                      party.partyName,
                                    )
                                  }
                                  title={
                                    amt === 0
                                      ? `${party.partyName} · click to enter amount`
                                      : `${party.partyName} · ${formatAud(amt)} · click to edit`
                                  }
                                  className={cn(
                                    "block w-full truncate rounded-sm border px-0.5 py-0.5 text-center tabular-nums transition select-none",
                                    "cursor-pointer border-[rgba(199,166,94,0.55)] bg-[rgba(199,166,94,0.1)]",
                                    amt === 0 && "text-muted",
                                    amt !== 0 && "bg-white font-medium text-foreground",
                                    "hover:border-[rgba(199,166,94,0.9)] hover:bg-[rgba(199,166,94,0.2)]",
                                  )}
                                >
                                  {amt === 0 ? "—" : formatAud(amt)}
                                </button>
                              </div>
                            );
                          }
                          const movableCount = (
                            contributorsByLayerCell.get(
                              `${layerMeta.id}:${row.categoryKey}:${week}`,
                            ) ?? []
                          ).filter(
                            (c) => isMovableInvoice(c) && c.partyName === party.partyName,
                          ).length;
                          const canDrag =
                            !layerReadOnly && !busy && !actualsLocked && movableCount > 0;
                          const isDrop =
                            dropTarget?.categoryKey === row.categoryKey &&
                            dropTarget.week === week;
                          const partyLineIds = new Set(
                            movableLinesForCell(
                              layerMeta.id,
                              row.categoryKey,
                              week,
                              party.partyName,
                            ).map((l) => l.lineId),
                          );
                          const isSource =
                            dragging?.categoryKey === row.categoryKey &&
                            dragging.fromWeek === week &&
                            dragging.lines.some((l) => partyLineIds.has(l.lineId));
                          if (layerReadOnly) {
                            return (
                              <button
                                key={`${layerMeta.id}-${row.categoryKey}-${party.partyName}-${week}`}
                                type="button"
                                className={cn(
                                  "border-r border-[rgba(24,40,91,0.1)] px-0.5 py-1 text-center tabular-nums text-muted/90 hover:bg-surface-2",
                                  amt === 0 && "text-muted",
                                  amt !== 0 && "font-medium text-foreground",
                                )}
                                title={
                                  amt === 0
                                    ? undefined
                                    : `${party.partyName} · ${formatAud(amt)} · click for invoices`
                                }
                                onClick={() => {
                                  setDrillInspectId(null);
                                  setDrill({
                                    layer: layerMeta.id,
                                    categoryKey: row.categoryKey,
                                    label: row.label,
                                    week,
                                    partyName: party.partyName,
                                  });
                                }}
                              >
                                {amt === 0 ? "—" : formatAud(amt)}
                              </button>
                            );
                          }
                          return (
                            <div
                              key={`${layerMeta.id}-${row.categoryKey}-${party.partyName}-${week}`}
                              data-cashflow-drop={`${row.categoryKey}:${week}`}
                              className="min-w-0 border-r border-[rgba(24,40,91,0.1)] p-0.5"
                              onDragOver={(e) => onCellDragOver(row.categoryKey, week, e)}
                              onDragLeave={() => {
                                if (
                                  dropTarget?.categoryKey === row.categoryKey &&
                                  dropTarget.week === week
                                ) {
                                  setDropTargetBoth(null);
                                }
                              }}
                              onDrop={(e) => onCellDrop(row.categoryKey, week, e)}
                            >
                              <button
                                type="button"
                                data-cashflow-drag={canDrag ? "true" : undefined}
                                onPointerDown={
                                  canDrag
                                    ? (e) =>
                                        onCellPointerDown(
                                          layerMeta.id,
                                          row.categoryKey,
                                          week,
                                          e,
                                          party.partyName,
                                        )
                                    : undefined
                                }
                                onPointerMove={canDrag ? onCellPointerMove : undefined}
                                onPointerUp={canDrag ? onCellPointerUp : undefined}
                                onPointerCancel={canDrag ? onCellPointerCancel : undefined}
                                onClick={() => {
                                  if (didDragRef.current) return;
                                  setDrillInspectId(null);
                                  setDrill({
                                    layer: layerMeta.id,
                                    categoryKey: row.categoryKey,
                                    label: row.label,
                                    week,
                                    partyName: party.partyName,
                                  });
                                }}
                                title={
                                  actualsLocked
                                    ? `${party.partyName} · ${formatAud(amt)} · closed week · click for detail`
                                    : canDrag
                                      ? `${party.partyName} · ${formatAud(amt)} · drag to move · click for invoices`
                                      : amt === 0
                                        ? `${party.partyName} · drop here`
                                        : `${party.partyName} · ${formatAud(amt)} · click for invoices`
                                }
                                className={cn(
                                  "relative block w-full truncate rounded-sm border py-0.5 text-center tabular-nums transition select-none",
                                  canDrag ? "pl-3 pr-0.5 touch-none" : "px-0.5",
                                  "border-[rgba(24,40,91,0.22)] bg-[rgba(24,40,91,0.03)]",
                                  canDrag && "cursor-grab active:cursor-grabbing",
                                  !canDrag && "cursor-pointer",
                                  amt === 0 && "text-muted",
                                  amt !== 0 && "bg-white font-medium text-foreground",
                                  isSource && "opacity-40 ring-1 ring-accent/40",
                                  isDrop && "border-accent bg-accent-soft ring-2 ring-accent",
                                  !isDrop &&
                                    !isSource &&
                                    "hover:border-accent/60 hover:bg-accent-soft/80",
                                )}
                              >
                                {canDrag ? (
                                  <GripVertical
                                    className="pointer-events-none absolute left-0.5 top-1/2 h-2.5 w-2.5 -translate-y-1/2 text-accent/50"
                                    aria-hidden
                                  />
                                ) : null}
                                {amt === 0 ? "—" : formatAud(amt)}
                              </button>
                            </div>
                          );
                        })}
                        <div
                          className={cn(
                            "border-r border-[rgba(24,40,91,0.16)] bg-[rgba(24,40,91,0.03)] px-0.5 py-1 text-center tabular-nums font-medium",
                            party.total === 0 && "text-muted",
                          )}
                          title={
                            party.total === 0
                              ? undefined
                              : `${party.partyName} · Total W1–W13 · ${formatAud(party.total)}`
                          }
                        >
                          {party.total === 0 ? "—" : formatAud(party.total)}
                        </div>
                      </div>
                    ))}
                    {expanded && canAddManual ? (
                      <div
                        className={cn(
                          WEEK_GRID,
                          "border-b border-[rgba(24,40,91,0.1)] bg-[rgba(24,40,91,0.01)] text-[10px]",
                        )}
                        role="row"
                      >
                        <button
                          type="button"
                          className="sticky left-0 z-[1] flex items-center gap-1 border-r border-[rgba(24,40,91,0.16)] bg-[rgba(199,166,94,0.06)] py-1.5 pl-7 pr-2 text-left text-accent hover:bg-[rgba(199,166,94,0.18)]"
                          onClick={() => openAddManual(layerMeta.id, row.categoryKey)}
                        >
                          <Plus className="h-3 w-3 shrink-0" aria-hidden />
                          Add named row…
                        </button>
                        {Array.from({ length: 13 }, (_, i) => (
                          <div
                            key={`add-${row.categoryKey}-${i}`}
                            className="border-r border-[rgba(24,40,91,0.08)]"
                          />
                        ))}
                        <div className="border-r border-[rgba(24,40,91,0.08)] bg-[rgba(24,40,91,0.02)]" />
                      </div>
                    ) : null}
                  </Fragment>
                );
              })}
            </div>
            <div
              className={cn(
                "flex shrink-0 flex-wrap items-center gap-x-4 gap-y-1.5 border-t px-3 py-2 text-[11px] text-muted",
                editingThisLayer
                  ? "border-[rgba(199,166,94,0.4)] bg-[rgba(199,166,94,0.08)]"
                  : "border-border",
              )}
            >
              {editingThisLayer ? (
                <>
                  <span className="inline-flex items-center gap-1.5">
                    <span
                      className="inline-block h-3.5 w-6 rounded-sm border border-[rgba(24,40,91,0.4)] bg-[rgba(24,40,91,0.05)]"
                      aria-hidden
                    />
                    <GripVertical className="h-3 w-3 text-accent/70" aria-hidden />
                    <span>
                      AR/AP — expand · drag invoices · + adds a named typed row ·{" "}
                      <Link href="/ar" className="text-accent underline-offset-2 hover:underline">
                        AR
                      </Link>
                      {" / "}
                      <Link href="/ap" className="text-accent underline-offset-2 hover:underline">
                        AP
                      </Link>
                    </span>
                  </span>
                  <span className="inline-flex items-center gap-1.5">
                    <span
                      className="inline-block h-3.5 w-6 rounded-sm border border-[rgba(199,166,94,0.7)] bg-[rgba(199,166,94,0.12)]"
                      aria-hidden
                    />
                    <Pencil className="h-3 w-3 text-[var(--gold)]" aria-hidden />
                    <span>Typed lines (payroll, rent, …) — click a week to edit</span>
                  </span>
                </>
              ) : layerMeta.id === "adjusted" ? (
                <span className="inline-flex items-center gap-1.5">
                  <Pencil className="h-3 w-3 text-[var(--gold)]" aria-hidden />
                  <span>
                    View only — click <span className="font-medium text-foreground">Edit table</span>{" "}
                    to drag invoices and type amounts
                  </span>
                </span>
              ) : (
                <span className="inline-flex items-center gap-1.5">
                  <span className="font-semibold text-foreground">View only</span>
                  Edit on Combined (Excel C)
                </span>
              )}
              <span className="inline-flex items-center gap-1.5">
                <span className="font-semibold text-foreground">$831k</span>
                Calculated — read-only ·{" "}
                <Link href="/bank" className="text-accent underline-offset-2 hover:underline">
                  Bank
                </Link>
              </span>
            </div>
          </Panel>
        );
      })}

      {drill ? (
        <Modal
          className="items-end bg-black/30 sm:items-center"
          onBackdropClick={() => {
            setDrill(null);
            setDrillInspectId(null);
          }}
        >
          <div
            className="max-h-[min(85dvh,85vh)] w-full max-w-3xl overflow-auto rounded-t-xl rounded-b-lg border border-border bg-surface-2 p-4 shadow-panel sm:rounded-lg"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="mb-3 flex items-start justify-between gap-2">
              <div className="min-w-0">
                <p className="text-2xl font-semibold tabular-nums tracking-tight">
                  {formatAud(drillCellTotal)}
                </p>
                <p className="mt-0.5 font-medium">
                  {drill.label}
                  {drill.partyName ? (
                    <span className="font-normal text-muted"> · {drill.partyName}</span>
                  ) : null}
                </p>
                <p className="text-sm text-muted">
                  Week {drill.week}
                  {drillCompanyGroups.length > 0
                    ? ` · ${drillCompanyGroups.length} compan${drillCompanyGroups.length === 1 ? "y" : "ies"}`
                    : ""}
                  {drillContributors.length > 0
                    ? ` · ${drillContributors.length} invoice${drillContributors.length === 1 ? "" : "s"}`
                    : ""}
                  {tableEditing && drill.layer === "adjusted"
                    ? " · Select companies → click a week"
                    : ""}
                </p>
              </div>
              <Button
                variant="secondary"
                onClick={() => {
                  setDrill(null);
                  setDrillInspectId(null);
                }}
              >
                Close
              </Button>
            </div>

            {drillFormula?.formula ? (
              <div className="mb-3 rounded-md border border-border bg-surface px-3 py-2">
                <p className="font-mono text-sm font-medium text-accent">{drillFormula.formula}</p>
                {drillFormula.inputs.length > 0 ? (
                  <ul className="mt-2 divide-y divide-border/50 text-sm">
                    {drillFormula.inputs.map((inp, idx) => (
                      <li
                        key={`${inp.role}-${inp.label}-${idx}`}
                        className="flex items-center justify-between gap-2 py-1.5 first:pt-0 last:pb-0"
                      >
                        <span className="min-w-0 truncate text-muted">
                          <span className="mr-1.5 text-[10px] uppercase tracking-wide text-muted/70">
                            {inp.role}
                          </span>
                          {inp.label}
                        </span>
                        <span className="shrink-0 tabular-nums font-medium">
                          {formatAud(inp.amount)}
                        </span>
                      </li>
                    ))}
                  </ul>
                ) : null}
              </div>
            ) : null}

            {drillCompanyGroups.length > 1 && !drill.partyName ? (
              <ul className="mb-3 divide-y divide-border/60 rounded-md border border-border bg-surface text-sm">
                {drillCompanyGroups.map((g) => (
                  <li
                    key={`sum-${g.partyName}`}
                    className="flex items-center justify-between gap-2 px-3 py-1.5"
                  >
                    <span className="min-w-0 truncate">{g.partyName}</span>
                    <span className="shrink-0 tabular-nums font-medium">{formatAud(g.total)}</span>
                  </li>
                ))}
              </ul>
            ) : null}

            {drillContributors.length > 0 ? (
              <div className="mb-3 flex flex-wrap items-center gap-x-4 gap-y-2">
                <label className="inline-flex cursor-pointer items-center gap-2 text-sm">
                  <input
                    type="checkbox"
                    className="h-4 w-4 accent-[var(--accent)]"
                    checked={groupByCompany}
                    onChange={(e) => setGroupByCompany(e.target.checked)}
                  />
                  Group by company
                </label>
                {tableEditing && drill.layer === "adjusted" ? (
                  <>
                    <label
                      className={cn(
                        "inline-flex items-center gap-2 text-sm",
                        busy ? "cursor-not-allowed opacity-50" : "cursor-pointer",
                      )}
                    >
                      <input
                        type="checkbox"
                        className="h-4 w-4 accent-[var(--accent)]"
                        checked={allDrillSelected}
                        disabled={busy}
                        onChange={toggleSelectAllInCell}
                      />
                      Select all
                    </label>
                    {selectedLineIds.size > 0 ? (
                      <Button variant="ghost" onClick={clearSelection}>
                        Clear ({selectedLineIds.size})
                      </Button>
                    ) : null}
                  </>
                ) : null}
              </div>
            ) : null}

            {tableEditing && drill.layer === "adjusted" && drillContributors.length > 0 ? (
              <>
                <div className="mb-1 flex items-baseline justify-between gap-2">
                  <p className="text-[10px] uppercase tracking-wide text-muted">Move to week</p>
                  {selectedLineIds.size > 0 ? (
                    <p className="text-sm font-medium tabular-nums">
                      Moving {formatAud(selectedMoveTotal)}
                      <span className="ml-1 font-normal text-muted">
                        ({selectedLineIds.size} selected)
                      </span>
                    </p>
                  ) : (
                    <p className="text-xs text-muted">Tick companies or invoices first</p>
                  )}
                </div>
                <div className="mb-4 -mx-1 overflow-x-auto px-1">
                  <div
                    className="min-w-[36rem] gap-1"
                    style={{ display: "grid", gridTemplateColumns: "repeat(13, minmax(0, 1fr))" }}
                  >
                    {Array.from({ length: 13 }, (_, i) => i + 1).map((w) => {
                      const isDrop =
                        dropTarget?.categoryKey === drill.categoryKey && dropTarget.week === w;
                      const isSource =
                        dragging?.lines.some((l) => l.week === w) ||
                        (dragging?.categoryKey === drill.categoryKey && dragging.fromWeek === w);
                      const canClickMove = selectedLineIds.size > 0 && !busy;
                      const weekAmt = drillCategoryWeekAmounts[w - 1] ?? 0;
                      return (
                        <button
                          key={w}
                          type="button"
                          disabled={busy}
                          onDragOver={(e) => onCellDragOver(drill.categoryKey, w, e)}
                          onDragLeave={() => {
                            if (dropTarget?.week === w) setDropTarget(null);
                          }}
                          onDrop={(e) => onCellDrop(drill.categoryKey, w, e)}
                          onClick={() => moveSelectionToWeek(w)}
                          title={
                            canClickMove
                              ? `Move ${formatAud(selectedMoveTotal)} to W${w}`
                              : "Select invoices first"
                          }
                          className={cn(
                            "flex min-w-0 flex-col items-center gap-0.5 rounded-md border px-0.5 py-1.5 text-center transition",
                            isDrop && "border-accent bg-accent-soft text-accent",
                            isSource && !isDrop && "opacity-50",
                            canClickMove &&
                              !isDrop &&
                              "border-accent/40 bg-accent-soft/40 text-accent hover:bg-accent-soft",
                            !canClickMove &&
                              !isDrop &&
                              !isSource &&
                              "border-border bg-surface text-muted",
                          )}
                        >
                          <span className="text-[11px] font-medium leading-none">W{w}</span>
                          <span className="w-full truncate text-[10px] tabular-nums leading-tight">
                            {formatAud(weekAmt)}
                          </span>
                        </button>
                      );
                    })}
                  </div>
                </div>
              </>
            ) : null}

            {drillContributors.length === 0 ? (
              <p className="text-sm text-muted">
                {drillFormula?.formula
                  ? "Calculated cell — figures above are the Excel-style inputs for this week."
                  : "No invoice lines in this cell. Drop targets above still work from the grid."}
              </p>
            ) : groupByCompany ? (
              <div className="space-y-3">
                {drillCompanyGroups.map((group) => {
                  const allSelected = group.items.every((c) => selectedLineIds.has(c.lineId));
                  const someSelected = group.items.some((c) => selectedLineIds.has(c.lineId));
                  return (
                    <div
                      key={group.partyName}
                      className={cn(
                        "overflow-hidden rounded-md border",
                        allSelected
                          ? "border-accent bg-accent-soft/30"
                          : someSelected
                            ? "border-accent/50"
                            : "border-border",
                      )}
                    >
                      <div className="flex items-center gap-2 border-b border-border bg-surface px-3 py-2 text-sm">
                        {tableEditing && drill.layer === "adjusted" ? (
                          <input
                            type="checkbox"
                            className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                            checked={allSelected}
                            ref={(el) => {
                              if (el) el.indeterminate = someSelected && !allSelected;
                            }}
                            onChange={() => toggleCompany(group.partyName)}
                            aria-label={`Select ${group.partyName}`}
                          />
                        ) : null}
                        <button
                          type="button"
                          draggable={tableEditing && drill.layer === "adjusted" && !busy}
                          onDragStart={(e) => {
                            const seed = group.items[0];
                            if (seed) startGroupedLineDrag(seed, e);
                          }}
                          onDragEnd={endDrag}
                          onClick={() => {
                            if (tableEditing && drill.layer === "adjusted") toggleCompany(group.partyName);
                          }}
                          className={cn(
                            "flex min-w-0 flex-1 items-center justify-between gap-2 text-left",
                            tableEditing && drill.layer === "adjusted"
                              ? "cursor-grab active:cursor-grabbing"
                              : "cursor-default",
                          )}
                        >
                          <div className="min-w-0">
                            <p className="truncate font-medium">{group.partyName}</p>
                            <p className="text-xs text-muted">
                              {group.items.length} invoice
                              {group.items.length === 1 ? "" : "s"}
                              {tableEditing && drill.layer === "adjusted" ? " · drag moves all" : ""}
                            </p>
                          </div>
                          <span className="shrink-0 tabular-nums font-medium">
                            {formatAud(group.total)}
                          </span>
                        </button>
                      </div>
                      <ul className="divide-y divide-border/70">
                        {group.items.map((c) => {
                          const selected = selectedLineIds.has(c.lineId);
                          const href = reviewHref(c);
                          const inspecting = drillInspectId === c.lineId;
                          const canMove = tableEditing && drill.layer === "adjusted";
                          return (
                            <li
                              key={c.lineId}
                              draggable={canMove && !busy}
                              onDragStart={(e) => startGroupedLineDrag(c, e)}
                              onDragEnd={endDrag}
                              onClick={() => {
                                if (canMove) toggleSelectLine(c);
                                setDrillInspectId((prev) =>
                                  prev === c.lineId ? null : c.lineId,
                                );
                              }}
                              className={cn(
                                "px-3 py-2 text-sm cursor-pointer",
                                selected && "bg-accent-soft/50",
                                inspecting && "bg-accent-soft/30",
                                dragging?.lines.some((l) => l.lineId === c.lineId) && "opacity-40",
                              )}
                            >
                              <div className="flex items-center gap-2">
                                {canMove ? (
                                  <input
                                    type="checkbox"
                                    className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                                    checked={selected}
                                    onChange={() => toggleSelectLine(c)}
                                    onClick={(ev) => ev.stopPropagation()}
                                    aria-label={`Select ${c.partyName} ${c.invoiceNumber}`}
                                  />
                                ) : null}
                                <div className="min-w-0 flex-1">
                                  <p className="truncate font-medium">
                                    {c.invoiceNumber}
                                    <span className="ml-1.5 font-normal text-muted">
                                      {c.partyName || "Unknown"}
                                    </span>
                                  </p>
                                  <p className="truncate text-xs text-muted">
                                    Inv {c.invoiceDate ? formatDate(c.invoiceDate) : "—"}
                                    {" · "}
                                    Due {c.dueDate ? formatDate(c.dueDate) : "—"}
                                    {c.currency ? ` · ${c.currency}` : ""}
                                    {c.hasAdjustment ? " · edited" : ""}
                                  </p>
                                </div>
                                <div className="flex shrink-0 items-center gap-2">
                                  <span className="tabular-nums">{formatAud(c.amount)}</span>
                                  {href ? (
                                    <Link
                                      href={href}
                                      className="rounded border border-border bg-white px-2 py-1 text-xs font-medium hover:bg-accent-soft"
                                      onClick={(ev) => {
                                        ev.stopPropagation();
                                        setDrill(null);
                                        setDrillInspectId(null);
                                      }}
                                    >
                                      Edit in {reviewSideLabel(c)}
                                    </Link>
                                  ) : null}
                                </div>
                              </div>
                              {inspecting ? (
                                <dl className="mt-2 grid grid-cols-2 gap-x-3 gap-y-1 rounded-md border border-border/70 bg-surface px-2.5 py-2 text-[11px] sm:grid-cols-3">
                                  <div>
                                    <dt className="text-muted">{partyIdLabel(c)}</dt>
                                    <dd className="font-medium">{c.partyExternalId || "—"}</dd>
                                  </div>
                                  <div>
                                    <dt className="text-muted">Invoice date</dt>
                                    <dd className="font-medium">
                                      {c.invoiceDate ? formatDate(c.invoiceDate) : "—"}
                                    </dd>
                                  </div>
                                  <div>
                                    <dt className="text-muted">Due date</dt>
                                    <dd className="font-medium">
                                      {c.dueDate ? formatDate(c.dueDate) : "—"}
                                    </dd>
                                  </div>
                                  <div>
                                    <dt className="text-muted">Amount (AUD)</dt>
                                    <dd className="font-medium tabular-nums">
                                      {formatAud(c.amount)}
                                    </dd>
                                  </div>
                                  <div>
                                    <dt className="text-muted">Currency</dt>
                                    <dd className="font-medium">
                                      {c.currency ?? "AUD"}
                                      {c.fxRateToAud != null && c.currency && c.currency !== "AUD"
                                        ? ` · FX ${c.fxRateToAud.toFixed(4)}`
                                        : ""}
                                    </dd>
                                  </div>
                                  <div>
                                    <dt className="text-muted">Days until due</dt>
                                    <dd className="font-medium">
                                      {c.daysUntilDue != null ? c.daysUntilDue : "—"}
                                      {c.daysOutstanding != null
                                        ? ` · ${c.daysOutstanding} outstanding`
                                        : ""}
                                    </dd>
                                  </div>
                                </dl>
                              ) : null}
                            </li>
                          );
                        })}
                      </ul>
                    </div>
                  );
                })}
              </div>
            ) : (
              <ul className="space-y-2">
                {drillContributors.map((c) => {
                  const selected = selectedLineIds.has(c.lineId);
                  const href = reviewHref(c);
                  const canMove = tableEditing && drill.layer === "adjusted";
                  const inspecting = drillInspectId === c.lineId;
                  return (
                    <li
                      key={c.lineId}
                      draggable={canMove && !busy}
                      onDragStart={(e) => startGroupedLineDrag(c, e)}
                      onDragEnd={endDrag}
                      onClick={() => {
                        if (canMove) toggleSelectLine(c);
                        setDrillInspectId((prev) => (prev === c.lineId ? null : c.lineId));
                      }}
                      className={cn(
                        "rounded-md border border-border bg-surface px-3 py-2 text-sm cursor-pointer",
                        canMove && "active:cursor-grabbing",
                        selected && "border-accent bg-accent-soft/40",
                        inspecting && !selected && "border-accent/50 bg-accent-soft/20",
                        dragging?.lines.some((l) => l.lineId === c.lineId) &&
                          "opacity-40 ring-1 ring-accent",
                      )}
                    >
                      <div className="flex items-center gap-2">
                        {canMove ? (
                          <input
                            type="checkbox"
                            className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                            checked={selected}
                            onChange={() => toggleSelectLine(c)}
                            onClick={(ev) => ev.stopPropagation()}
                            aria-label={`Select ${c.partyName} ${c.invoiceNumber}`}
                          />
                        ) : null}
                        <div className="min-w-0 flex-1">
                          <p className="truncate font-medium">
                            {c.invoiceNumber}
                            <span className="ml-1.5 font-normal text-muted">
                              {c.partyName || "Unknown"}
                            </span>
                          </p>
                          <p className="truncate text-xs text-muted">
                            Inv {c.invoiceDate ? formatDate(c.invoiceDate) : "—"}
                            {" · "}
                            Due {c.dueDate ? formatDate(c.dueDate) : "—"}
                            {c.currency ? ` · ${c.currency}` : ""}
                            {c.hasAdjustment ? " · edited" : ""}
                          </p>
                        </div>
                        <div className="flex shrink-0 items-center gap-2">
                          <span className="tabular-nums">{formatAud(c.amount)}</span>
                          {href ? (
                            <Link
                              href={href}
                              className="rounded border border-border bg-white px-2 py-1 text-xs font-medium hover:bg-accent-soft"
                              onClick={(ev) => {
                                ev.stopPropagation();
                                setDrill(null);
                                setDrillInspectId(null);
                              }}
                            >
                              Edit in {reviewSideLabel(c)}
                            </Link>
                          ) : null}
                        </div>
                      </div>
                      {inspecting ? (
                        <dl className="mt-2 grid grid-cols-2 gap-x-3 gap-y-1 rounded-md border border-border/70 bg-surface-2 px-2.5 py-2 text-[11px] sm:grid-cols-3">
                          <div>
                            <dt className="text-muted">{partyIdLabel(c)}</dt>
                            <dd className="font-medium">{c.partyExternalId || "—"}</dd>
                          </div>
                          <div>
                            <dt className="text-muted">Invoice date</dt>
                            <dd className="font-medium">
                              {c.invoiceDate ? formatDate(c.invoiceDate) : "—"}
                            </dd>
                          </div>
                          <div>
                            <dt className="text-muted">Due date</dt>
                            <dd className="font-medium">
                              {c.dueDate ? formatDate(c.dueDate) : "—"}
                            </dd>
                          </div>
                          <div>
                            <dt className="text-muted">Amount (AUD)</dt>
                            <dd className="font-medium tabular-nums">{formatAud(c.amount)}</dd>
                          </div>
                          <div>
                            <dt className="text-muted">Currency</dt>
                            <dd className="font-medium">
                              {c.currency ?? "AUD"}
                              {c.fxRateToAud != null && c.currency && c.currency !== "AUD"
                                ? ` · FX ${c.fxRateToAud.toFixed(4)}`
                                : ""}
                            </dd>
                          </div>
                          <div>
                            <dt className="text-muted">Days until due</dt>
                            <dd className="font-medium">
                              {c.daysUntilDue != null ? c.daysUntilDue : "—"}
                              {c.daysOutstanding != null
                                ? ` · ${c.daysOutstanding} outstanding`
                                : ""}
                            </dd>
                          </div>
                        </dl>
                      ) : null}
                    </li>
                  );
                })}
              </ul>
            )}
          </div>
        </Modal>
      ) : null}

      {planEdit ? (
        <Modal onBackdropClick={() => setPlanEdit(null)}>
          <div
            className="w-full max-w-md rounded-lg border border-border bg-surface-2 p-4 shadow-panel"
            onClick={(e) => e.stopPropagation()}
          >
            <p className="mb-1 font-medium">
              {planEdit.manualName ? "Manual payment" : "Adjust"} · {planEdit.label}
            </p>
            <p className="mb-3 text-sm text-muted">
              Week {planEdit.week} · typed amount on Combined forecast
            </p>
            <label className="mb-2 block text-xs text-muted">
              Amount (AUD)
              <input
                className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                value={planAmount}
                onChange={(e) => setPlanAmount(e.target.value)}
                placeholder="e.g. 2500"
                autoFocus
              />
            </label>
            <label className="mb-3 flex items-start gap-2 text-sm">
              <input
                type="checkbox"
                className="mt-0.5"
                checked={planRepeatWeekly}
                onChange={(e) => setPlanRepeatWeekly(e.target.checked)}
              />
              <span>Apply this amount to every week (W1–W13)</span>
            </label>
            <p className="mb-3 text-xs text-muted">Set amount to 0 to clear.</p>
            <div className="flex items-center justify-between gap-2">
              {planEdit.manualName ? (
                <Button
                  variant="secondary"
                  disabled={busy}
                  onClick={() =>
                    void removeNamedManual(planEdit.categoryKey, planEdit.manualName!)
                  }
                >
                  Remove row
                </Button>
              ) : (
                <span />
              )}
              <div className="flex gap-2">
                <Button variant="secondary" onClick={() => setPlanEdit(null)}>
                  Cancel
                </Button>
                <Button disabled={busy} onClick={() => void submitPlan()}>
                  Save
                </Button>
              </div>
            </div>
          </div>
        </Modal>
      ) : null}

      {addManual ? (
        <Modal onBackdropClick={() => setAddManual(null)}>
          <div
            className="w-full max-w-md rounded-lg border border-border bg-surface-2 p-4 shadow-panel"
            onClick={(e) => e.stopPropagation()}
          >
            <p className="mb-1 font-medium">Add named payment row</p>
            <p className="mb-3 text-sm text-muted">
              Creates a typed row under the category — enter week amounts by clicking cells.
            </p>
            <label className="mb-2 block text-xs text-muted">
              Name
              <input
                className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                value={addManualName}
                onChange={(e) => setAddManualName(e.target.value)}
                placeholder="e.g. Acme Pty Ltd · March bill"
                autoFocus
              />
            </label>
            <label className="mb-2 block text-xs text-muted">
              Category
              <select
                className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                value={addManualCategory}
                onChange={(e) => setAddManualCategory(e.target.value)}
              >
                {categoryOptions.map((opt) => (
                  <option key={opt.key} value={opt.key}>
                    {opt.label}
                  </option>
                ))}
              </select>
            </label>
            <div className="mb-3 grid grid-cols-2 gap-2">
              <label className="block text-xs text-muted">
                First week (optional)
                <select
                  className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                  value={addManualWeek}
                  onChange={(e) => setAddManualWeek(Number(e.target.value))}
                >
                  {Array.from({ length: 13 }, (_, i) => i + 1).map((w) => (
                    <option key={w} value={w}>
                      W{w}
                    </option>
                  ))}
                </select>
              </label>
              <label className="block text-xs text-muted">
                Amount (optional)
                <input
                  className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                  value={addManualAmount}
                  onChange={(e) => setAddManualAmount(e.target.value)}
                  placeholder="leave blank"
                />
              </label>
            </div>
            <div className="flex justify-end gap-2">
              <Button variant="secondary" onClick={() => setAddManual(null)}>
                Cancel
              </Button>
              <Button disabled={busy} onClick={() => void submitAddManual()}>
                Add row
              </Button>
            </div>
          </div>
        </Modal>
      ) : null}

      {adjustLineId ? (
        <Modal onBackdropClick={() => setAdjustLineId(null)}>
          <div
            className="w-full max-w-md rounded-lg border border-border bg-surface-2 p-4 shadow-panel"
            onClick={(e) => e.stopPropagation()}
          >
            <p className="mb-1 font-medium">Adjust payment</p>
            <p className="mb-3 text-sm text-muted">{adjustLabel}</p>
            <label className="mb-2 block text-xs text-muted">
              Week
              <select
                className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                value={adjustWeek}
                onChange={(e) => setAdjustWeek(Number(e.target.value))}
              >
                {Array.from({ length: 13 }, (_, i) => i + 1).map((w) => (
                  <option key={w} value={w}>
                    W{w}
                  </option>
                ))}
              </select>
            </label>
            <label className="mb-2 block text-xs text-muted">
              Amount
              <input
                className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                value={newAmount}
                onChange={(e) => setNewAmount(e.target.value)}
              />
            </label>
            <label className="mb-3 block text-xs text-muted">
              Reason
              <input
                className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm"
                value={reason}
                onChange={(e) => setReason(e.target.value)}
              />
            </label>
            <div className="flex justify-end gap-2">
              <Button variant="secondary" onClick={() => setAdjustLineId(null)}>
                Cancel
              </Button>
              <Button disabled={busy} onClick={() => void submitAdjust()}>
                Save
              </Button>
            </div>
          </div>
        </Modal>
      ) : null}

      {pushConfirmOpen ? (
        <Modal
          onBackdropClick={() => {
            setPushConfirmOpen(false);
            setPushConfirmed(false);
            setPushArFile(null);
            setPushApFile(null);
          }}
        >
          <div
            className="w-full max-w-md rounded-lg border border-border bg-surface-2 p-4 shadow-panel"
            onClick={(e) => e.stopPropagation()}
          >
            <p className="mb-2 font-medium">Push data</p>
            <p className="mb-3 text-sm text-muted">
              {!sourceLoaded
                ? "Checking the data source in the header…"
                : pushKind === "csv"
                  ? `Write the current schedule back into your original files (${csvLabel}). Choose the same AR/AP CSVs, then confirm Replace in the save dialog.`
                  : pushKind === "xlsx"
                    ? "Write the current schedule back into your original Excel workbook. Choose the same file, then confirm Replace in the save dialog."
                    : pushKind === "other"
                      ? "Source is Business Central (or demo). Push data writes into a CSV or Excel file you choose — use Data Sources if you need a file-backed source."
                      : "Choose your original .csv or .xlsx and push the current schedule back into it."}
            </p>
            {pushKind === "csv" ? (
              <div className="mb-4 space-y-2">
                {wantPushAr ? (
                  <div className="flex items-center justify-between gap-2 rounded-md border border-border bg-surface px-3 py-2">
                    <div className="min-w-0">
                      <p className="text-xs uppercase tracking-wide text-muted">Receivables (AR)</p>
                      <p className="truncate text-sm">{pushArFile?.name ?? csvArLabel}</p>
                    </div>
                    <Button
                      variant="secondary"
                      disabled={busy}
                      onClick={() => choosePushCsv("ar")}
                    >
                      {pushArFile ? "Change" : "Choose .csv"}
                    </Button>
                  </div>
                ) : null}
                {wantPushAp ? (
                  <div className="flex items-center justify-between gap-2 rounded-md border border-border bg-surface px-3 py-2">
                    <div className="min-w-0">
                      <p className="text-xs uppercase tracking-wide text-muted">Payables (AP)</p>
                      <p className="truncate text-sm">{pushApFile?.name ?? csvApLabel}</p>
                    </div>
                    <Button
                      variant="secondary"
                      disabled={busy}
                      onClick={() => choosePushCsv("ap")}
                    >
                      {pushApFile ? "Change" : "Choose .csv"}
                    </Button>
                  </div>
                ) : null}
              </div>
            ) : null}
            {pushKind === "other" ? null : (
              <label className="mb-4 flex items-start gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={pushConfirmed}
                  onChange={(e) => setPushConfirmed(e.target.checked)}
                  className="mt-0.5"
                />
                <span>
                  {pushKind === "csv"
                    ? "I confirm I want to push data back into the chosen original AR/AP CSV files."
                    : pushKind === "xlsx"
                      ? "I confirm I want to push data back into my original workbook."
                      : "I confirm I want to push data into the file I choose."}
                </span>
              </label>
            )}
            <div className="flex justify-end gap-2">
              <Button
                variant="secondary"
                onClick={() => {
                  setPushConfirmOpen(false);
                  setPushConfirmed(false);
                  setPushArFile(null);
                  setPushApFile(null);
                }}
              >
                Cancel
              </Button>
              {pushKind === "other" ? null : pushKind === "csv" ? (
                <Button
                  disabled={!sourceLoaded || !csvPushReady || busy}
                  onClick={() => void onPushCsvPair()}
                >
                  Push data
                </Button>
              ) : (
                <Button
                  disabled={!sourceLoaded || !pushConfirmed || busy}
                  onClick={() => choosePushExcel()}
                >
                  Push data
                </Button>
              )}
            </div>
          </div>
        </Modal>
      ) : null}

      <CategoriesManager
        open={categoriesOpen}
        onClose={() => {
          setCategoriesOpen(false);
          void load();
        }}
      />
    </div>
  );
}
