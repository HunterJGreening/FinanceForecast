"use client";

import { type DragEvent, type ReactNode, useRef, useState } from "react";
import { GripVertical, Plus, Settings2, Trash2, X } from "lucide-react";
import type { ExecutiveDashboardDto, ForecastScenario } from "@/lib/api";
import { cn, formatAud } from "@/lib/utils";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Panel } from "@/components/ui/panel";
import {
  Bar,
  CartesianGrid,
  ComposedChart,
  Legend,
  Line,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import {
  CashPathSettings,
  computeMetric,
  createWidget,
  DashboardWidgetInstance,
  DashboardWidgetType,
  KpiWidgetSettings,
  METRIC_CALC_OPTIONS,
  MetricCalc,
  MetricWidgetSettings,
  spanClass,
  TopMoversSettings,
  WIDGET_CATALOG,
  WidgetSpan,
} from "@/lib/dashboard-widgets";

const DND_MIME = "application/x-dashboard-widget";

function compact(value: number) {
  if (Math.abs(value) >= 1_000_000) return `${(value / 1_000_000).toFixed(1)}M`;
  if (Math.abs(value) >= 1_000) return `${Math.round(value / 1_000)}k`;
  return String(Math.round(value));
}

type Props = {
  layout: DashboardWidgetInstance[];
  data: ExecutiveDashboardDto;
  scenario: ForecastScenario;
  onChangeLayout: (layout: DashboardWidgetInstance[]) => void;
  onOpenLineage: (lineId: string) => void;
};

export function DashboardWidgetGrid({
  layout,
  data,
  scenario,
  onChangeLayout,
  onOpenLineage,
}: Props) {
  const [dragId, setDragId] = useState<string | null>(null);
  const [overId, setOverId] = useState<string | null>(null);
  const [addOpen, setAddOpen] = useState(false);
  const [editId, setEditId] = useState<string | null>(null);
  const dragIdRef = useRef<string | null>(null);

  const chartData = data.weeklyTotals.map((w) => ({
    week: `W${w.week}`,
    weekNum: w.week,
    inflows: w.inflows,
    outflows: w.outflows,
    closingCash: w.closingCash,
  }));

  const tooltipNotes = (() => {
    const map = new Map<number, string[]>();
    for (const c of data.weekContributors ?? []) {
      const list = map.get(c.week) ?? [];
      if (list.length < 5) {
        list.push(`${c.partyName} · ${c.invoiceNumber}: ${formatAud(c.amount)}`);
      }
      map.set(c.week, list);
    }
    return map;
  })();

  function reorder(fromId: string, toId: string) {
    if (fromId === toId) return;
    const from = layout.findIndex((w) => w.id === fromId);
    const to = layout.findIndex((w) => w.id === toId);
    if (from < 0 || to < 0) return;
    const next = [...layout];
    const [item] = next.splice(from, 1);
    next.splice(to, 0, item);
    onChangeLayout(next);
  }

  function updateWidget(id: string, patch: Partial<DashboardWidgetInstance>) {
    onChangeLayout(layout.map((w) => (w.id === id ? { ...w, ...patch } : w)));
  }

  function removeWidget(id: string) {
    onChangeLayout(layout.filter((w) => w.id !== id));
    if (editId === id) setEditId(null);
  }

  function addWidget(type: DashboardWidgetType) {
    onChangeLayout([...layout, createWidget(type)]);
    setAddOpen(false);
  }

  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-muted">
          Drag the handle to rearrange · click the gear to change calculation / size · add widgets
          below
        </p>
        <Button variant="secondary" onClick={() => setAddOpen((v) => !v)}>
          <Plus className="h-4 w-4" />
          Add widget
        </Button>
      </div>

      {addOpen ? (
        <div className="grid gap-2 rounded-md border border-border bg-surface-2 p-3 sm:grid-cols-2 lg:grid-cols-3">
          {WIDGET_CATALOG.map((c) => (
            <button
              key={c.type}
              type="button"
              onClick={() => addWidget(c.type)}
              className="rounded-md border border-border bg-surface px-3 py-2.5 text-left transition hover:border-gold/50 hover:bg-accent-soft/40"
            >
              <p className="text-sm font-medium text-foreground">{c.label}</p>
              <p className="mt-0.5 text-xs text-muted">{c.description}</p>
            </button>
          ))}
        </div>
      ) : null}

      <div className="grid grid-cols-1 gap-3 md:grid-cols-2 xl:grid-cols-4">
        {layout.map((widget) => (
          <div
            key={widget.id}
            className={cn(
              spanClass(widget.span),
              "relative transition",
              overId === widget.id && dragId && dragId !== widget.id && "ring-2 ring-accent/40",
              dragId === widget.id && "opacity-60",
            )}
            onDragOver={(e) => {
              e.preventDefault();
              setOverId(widget.id);
            }}
            onDrop={(e) => {
              e.preventDefault();
              const from =
                dragIdRef.current ??
                e.dataTransfer.getData(DND_MIME) ??
                e.dataTransfer.getData("text/plain");
              if (from) reorder(from, widget.id);
              setDragId(null);
              setOverId(null);
              dragIdRef.current = null;
            }}
          >
            <WidgetChrome
              widget={widget}
              editing={editId === widget.id}
              onToggleEdit={() => setEditId((id) => (id === widget.id ? null : widget.id))}
              onRemove={() => removeWidget(widget.id)}
              onDragStart={(e) => {
                dragIdRef.current = widget.id;
                setDragId(widget.id);
                e.dataTransfer.setData(DND_MIME, widget.id);
                e.dataTransfer.setData("text/plain", widget.id);
                e.dataTransfer.effectAllowed = "move";
              }}
              onDragEnd={() => {
                setDragId(null);
                setOverId(null);
                dragIdRef.current = null;
              }}
              onChangeSpan={(span) => updateWidget(widget.id, { span })}
              onChangeSettings={(settings) => updateWidget(widget.id, { settings })}
            >
              <WidgetBody
                widget={widget}
                data={data}
                scenario={scenario}
                chartData={chartData}
                tooltipNotes={tooltipNotes}
                onOpenLineage={onOpenLineage}
              />
            </WidgetChrome>
          </div>
        ))}
      </div>

      {layout.length === 0 ? (
        <Panel>
          <p className="text-sm text-muted">No widgets yet. Click Add widget to build your board.</p>
        </Panel>
      ) : null}
    </div>
  );
}

function WidgetChrome({
  widget,
  editing,
  children,
  onToggleEdit,
  onRemove,
  onDragStart,
  onDragEnd,
  onChangeSpan,
  onChangeSettings,
}: {
  widget: DashboardWidgetInstance;
  editing: boolean;
  children: ReactNode;
  onToggleEdit: () => void;
  onRemove: () => void;
  onDragStart: (e: DragEvent) => void;
  onDragEnd: () => void;
  onChangeSpan: (span: WidgetSpan) => void;
  onChangeSettings: (settings: DashboardWidgetInstance["settings"]) => void;
}) {
  const title = widgetTitle(widget);

  return (
    <Panel className="flex h-full flex-col overflow-hidden p-0">
      <div className="flex items-center gap-1 border-b border-border bg-surface px-2 py-1.5">
        <button
          type="button"
          draggable
          onDragStart={onDragStart}
          onDragEnd={onDragEnd}
          className="inline-flex cursor-grab items-center rounded p-1 text-muted hover:bg-accent-soft hover:text-foreground active:cursor-grabbing"
          aria-label="Drag to reorder"
        >
          <GripVertical className="h-4 w-4" />
        </button>
        <p className="min-w-0 flex-1 truncate text-xs font-medium text-foreground">{title}</p>
        <button
          type="button"
          onClick={onToggleEdit}
          className={cn(
            "rounded p-1 text-muted hover:bg-accent-soft hover:text-foreground",
            editing && "bg-accent-soft text-accent",
          )}
          aria-label="Widget settings"
        >
          <Settings2 className="h-3.5 w-3.5" />
        </button>
        <button
          type="button"
          onClick={onRemove}
          className="rounded p-1 text-muted hover:bg-danger/10 hover:text-danger"
          aria-label="Remove widget"
        >
          <Trash2 className="h-3.5 w-3.5" />
        </button>
      </div>

      {editing ? (
        <div className="space-y-2 border-b border-border bg-surface-2 px-3 py-2">
          <div className="flex flex-wrap items-center gap-1.5">
            <span className="text-[10px] uppercase tracking-wide text-muted">Width</span>
            {([1, 2, 4] as WidgetSpan[]).map((s) => (
              <button
                key={s}
                type="button"
                onClick={() => onChangeSpan(s)}
                className={cn(
                  "rounded px-2 py-0.5 text-[11px]",
                  widget.span === s
                    ? "bg-accent-soft font-medium text-accent"
                    : "border border-border text-muted hover:bg-surface",
                )}
              >
                {s === 1 ? "S" : s === 2 ? "M" : "Full"}
              </button>
            ))}
            <button
              type="button"
              onClick={onToggleEdit}
              className="ml-auto rounded p-1 text-muted hover:bg-surface"
              aria-label="Close settings"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          </div>
          <WidgetSettingsEditor widget={widget} onChange={onChangeSettings} />
        </div>
      ) : null}

      <div className="min-h-0 flex-1 p-3">{children}</div>
    </Panel>
  );
}

function widgetTitle(widget: DashboardWidgetInstance) {
  const cat = WIDGET_CATALOG.find((c) => c.type === widget.type);
  if (widget.type === "kpi" || widget.type === "metric") {
    const calc = (widget.settings as KpiWidgetSettings | MetricWidgetSettings).calc;
    return METRIC_CALC_OPTIONS.find((o) => o.id === calc)?.label ?? cat?.label ?? widget.type;
  }
  return cat?.label ?? widget.type;
}

function WidgetSettingsEditor({
  widget,
  onChange,
}: {
  widget: DashboardWidgetInstance;
  onChange: (settings: DashboardWidgetInstance["settings"]) => void;
}) {
  if (widget.type === "kpi" || widget.type === "metric") {
    const calc = (widget.settings as KpiWidgetSettings).calc;
    return (
      <label className="block text-xs text-muted">
        Calculation
        <select
          className="mt-1 w-full rounded-md border border-border bg-surface px-2 py-1.5 text-sm text-foreground"
          value={calc}
          onChange={(e) => onChange({ calc: e.target.value as MetricCalc })}
        >
          {METRIC_CALC_OPTIONS.map((o) => (
            <option key={o.id} value={o.id}>
              {o.label}
            </option>
          ))}
        </select>
      </label>
    );
  }

  if (widget.type === "cashPath") {
    const s = widget.settings as CashPathSettings;
    return (
      <div className="flex flex-wrap gap-2 text-xs">
        {(
          [
            ["receipts", "Receipts"],
            ["payments", "Payments"],
            ["closingCash", "Closing"],
          ] as const
        ).map(([key, label]) => (
          <label key={key} className="inline-flex items-center gap-1.5 text-muted">
            <input
              type="checkbox"
              checked={s[key]}
              onChange={(e) => onChange({ ...s, [key]: e.target.checked })}
            />
            {label}
          </label>
        ))}
      </div>
    );
  }

  if (widget.type === "topMovers") {
    const s = widget.settings as TopMoversSettings;
    return (
      <div className="flex flex-wrap gap-1.5">
        {([5, 12, 20] as const).map((n) => (
          <button
            key={n}
            type="button"
            onClick={() => onChange({ count: n })}
            className={cn(
              "rounded px-2 py-0.5 text-[11px]",
              s.count === n
                ? "bg-accent-soft font-medium text-accent"
                : "border border-border text-muted hover:bg-surface",
            )}
          >
            Top {n}
          </button>
        ))}
      </div>
    );
  }

  return <p className="text-[11px] text-muted">No extra settings for this widget.</p>;
}

function WidgetBody({
  widget,
  data,
  scenario,
  chartData,
  tooltipNotes,
  onOpenLineage,
}: {
  widget: DashboardWidgetInstance;
  data: ExecutiveDashboardDto;
  scenario: ForecastScenario;
  chartData: { week: string; weekNum: number; inflows: number; outflows: number; closingCash: number }[];
  tooltipNotes: Map<number, string[]>;
  onOpenLineage: (lineId: string) => void;
}) {
  if (widget.type === "kpi" || widget.type === "metric") {
    const calc = (widget.settings as KpiWidgetSettings).calc;
    const m = computeMetric(calc, data);
    return (
      <button
        type="button"
        className="w-full text-left"
        onClick={() => (m.lineageLineId ? onOpenLineage(m.lineageLineId) : undefined)}
      >
        <p className="text-[10px] uppercase tracking-[0.12em] text-muted">{m.label}</p>
        <p className="mt-2 font-display text-2xl font-semibold">{m.display}</p>
        {widget.type === "metric" ? (
          <p className="mt-1 text-[11px] text-muted">
            {METRIC_CALC_OPTIONS.find((o) => o.id === calc)?.hint}
          </p>
        ) : null}
      </button>
    );
  }

  if (widget.type === "cashPath") {
    const s = widget.settings as CashPathSettings;
    return (
      <div>
        <p className="mb-2 text-xs text-muted">
          {scenario} · bars = receipts/payments · line = closing
        </p>
        <div className="h-64">
          <ResponsiveContainer width="100%" height="100%">
            <ComposedChart data={chartData}>
              <CartesianGrid strokeDasharray="3 3" stroke="rgba(24,40,91,0.1)" />
              <XAxis dataKey="week" fontSize={11} stroke="#787566" />
              <YAxis
                yAxisId="flow"
                fontSize={11}
                stroke="#787566"
                tickFormatter={(v) => compact(Number(v))}
              />
              <YAxis
                yAxisId="cash"
                orientation="right"
                fontSize={11}
                stroke="#787566"
                tickFormatter={(v) => compact(Number(v))}
              />
              <Tooltip
                formatter={(value, name) => [formatAud(Number(value)), String(name)]}
                labelFormatter={(label, payload) => {
                  const weekNum = payload?.[0]?.payload?.weekNum as number | undefined;
                  const notes = weekNum ? (tooltipNotes.get(weekNum) ?? []) : [];
                  return notes.length ? `${label}\n${notes.join("\n")}` : String(label);
                }}
              />
              <Legend />
              {s.receipts ? (
                <Bar yAxisId="flow" dataKey="inflows" name="Receipts" fill="#18285b" radius={[2, 2, 0, 0]} />
              ) : null}
              {s.payments ? (
                <Bar yAxisId="flow" dataKey="outflows" name="Payments" fill="#787566" radius={[2, 2, 0, 0]} />
              ) : null}
              {s.closingCash ? (
                <Line
                  yAxisId="cash"
                  type="monotone"
                  dataKey="closingCash"
                  name="Closing cash"
                  stroke="#c7a65e"
                  strokeWidth={2.5}
                  dot={{ r: 3, fill: "#c7a65e" }}
                />
              ) : null}
            </ComposedChart>
          </ResponsiveContainer>
        </div>
      </div>
    );
  }

  if (widget.type === "topMovers") {
    const count = (widget.settings as TopMoversSettings).count;
    const movers = data.topMovers.slice(0, count);
    return (
      <div className="overflow-auto">
        <table className="w-full border-collapse text-left text-sm">
          <thead className="bg-surface text-[10px] uppercase tracking-wide text-muted">
            <tr>
              <th className="border border-border px-2 py-1.5">Party</th>
              <th className="border border-border px-2 py-1.5">Invoice</th>
              <th className="border border-border px-2 py-1.5">Flow</th>
              <th className="border border-border px-2 py-1.5 text-right">Amount</th>
            </tr>
          </thead>
          <tbody>
            {movers.map((m) => (
              <tr
                key={`${m.partyName}-${m.invoiceNumber}-${m.flow}`}
                className="cursor-pointer hover:bg-accent-soft/40"
                onClick={() => (m.lineageLineId ? onOpenLineage(m.lineageLineId) : undefined)}
              >
                <td className="border border-border px-2 py-1.5 font-medium">{m.partyName}</td>
                <td className="border border-border px-2 py-1.5 font-mono text-xs">{m.invoiceNumber}</td>
                <td className="border border-border px-2 py-1.5">
                  <Badge tone={m.flow === "Inflow" ? "accent" : "neutral"}>{m.flow}</Badge>
                </td>
                <td className="border border-border px-2 py-1.5 text-right font-mono text-xs">
                  {formatAud(m.amount)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    );
  }

  if (widget.type === "drivers") {
    return (
      <div className="overflow-auto">
        <table className="w-full border-collapse text-left text-sm">
          <thead className="bg-surface text-[10px] uppercase tracking-wide text-muted">
            <tr>
              <th className="border border-border px-2 py-1.5">Driver</th>
              <th className="border border-border px-2 py-1.5">Week</th>
              <th className="border border-border px-2 py-1.5 text-right">Amount</th>
            </tr>
          </thead>
          <tbody>
            {data.drivers.map((d) => (
              <tr
                key={`${d.label}-${d.week}-${d.amount}`}
                className="cursor-pointer hover:bg-accent-soft/40"
                onClick={() => (d.lineageLineId ? onOpenLineage(d.lineageLineId) : undefined)}
              >
                <td className="border border-border px-2 py-1.5 font-medium">{d.label}</td>
                <td className="border border-border px-2 py-1.5 text-muted">{d.detail}</td>
                <td className="border border-border px-2 py-1.5 text-right font-mono text-xs">
                  {formatAud(d.amount)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    );
  }

  if (widget.type === "scenarioBands") {
    return (
      <div className="grid gap-2 sm:grid-cols-3">
        {data.scenarioComparisons.map((band) => (
          <div
            key={band.scenario}
            className={cn(
              "rounded-md border border-border bg-surface p-2.5",
              band.scenario === scenario && "border-accent/40 bg-accent-soft/40",
            )}
          >
            <p className="text-[10px] uppercase tracking-wide text-muted">
              {band.band} · {band.scenario}
            </p>
            <p className="mt-1 font-display text-lg font-semibold">
              {formatAud(band.closingCashWeek13)}
            </p>
            <p className="mt-0.5 text-[11px] text-muted">
              {formatAud(band.lowestWeeklyClosing)} – {formatAud(band.highestWeeklyClosing)}
            </p>
          </div>
        ))}
      </div>
    );
  }

  return null;
}
