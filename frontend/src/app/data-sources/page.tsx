"use client";

import { useCallback, useEffect, useState } from "react";
import {
  api,
  apiBaseUrl,
  DataSourceStatusDto,
  FieldMappingDto,
  ImportBatch,
  mappingsToColumnMap,
  PaymentCsvPreviewResult,
} from "@/lib/api";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { applyMappingSource, FieldMappingPanel } from "@/components/field-mapping-panel";
import { SqlResultsGrid } from "@/components/sql-results-grid";
import { ErrorState, PageHeader, Panel } from "@/components/ui/panel";
import { notifyDatasetCleared, notifyForecastRun } from "@/lib/dataset-events";

export default function DataSourcesPage() {
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const [status, setStatus] = useState<DataSourceStatusDto | null>(null);
  const [arCsvFile, setArCsvFile] = useState<File | null>(null);
  const [apCsvFile, setApCsvFile] = useState<File | null>(null);
  const [arCsvPreview, setArCsvPreview] = useState<PaymentCsvPreviewResult | null>(null);
  const [apCsvPreview, setApCsvPreview] = useState<PaymentCsvPreviewResult | null>(null);
  const [arCsvMappings, setArCsvMappings] = useState<FieldMappingDto[]>([]);
  const [apCsvMappings, setApCsvMappings] = useState<FieldMappingDto[]>([]);
  const [csvTake, setCsvTake] = useState(400);
  const [lastBatch, setLastBatch] = useState<ImportBatch | null>(null);

  const refreshStatus = useCallback(() => {
    api.dataSourceStatus().then(setStatus).catch(() => undefined);
  }, []);

  useEffect(() => {
    refreshStatus();
  }, [refreshStatus]);

  async function disconnectDataset() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const next = await api.disconnectCsv();
      setStatus(next);
      setLastBatch(null);
      setArCsvFile(null);
      setApCsvFile(null);
      setArCsvPreview(null);
      setApCsvPreview(null);
      setArCsvMappings([]);
      setApCsvMappings([]);
      notifyDatasetCleared();
      setMessage("Dataset removed — live AR/AP and forecasts cleared (prior imports stay in history).");
    } catch (e) {
      setError(e instanceof Error ? e.message : "Disconnect failed");
    } finally {
      setBusy(false);
    }
  }

  async function previewCsv(side: "ar" | "ap", mappingsOverride?: FieldMappingDto[] | null) {
    const file = side === "ar" ? arCsvFile : apCsvFile;
    if (!file) return;
    setBusy(true);
    setError(null);
    try {
      const current = mappingsOverride ?? (side === "ar" ? arCsvMappings : apCsvMappings);
      const columnMap =
        mappingsOverride === null
          ? undefined
          : current.length
            ? mappingsToColumnMap(current)
            : undefined;
      const result = await api.previewPaymentCsv(file, side, columnMap);
      if (side === "ar") {
        setArCsvPreview(result);
        setArCsvMappings(result.mappings ?? []);
      } else {
        setApCsvPreview(result);
        setApCsvMappings(result.mappings ?? []);
      }
      if (result.errors.length) setError(result.errors.join("; "));
      else setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : "CSV preview failed");
    } finally {
      setBusy(false);
    }
  }

  async function importSelected() {
    if (!arCsvFile && !apCsvFile) {
      setError("Choose an AR and/or AP payment CSV first.");
      return;
    }

    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const parts: string[] = [];
      let last: ImportBatch | null = null;
      let arCount = 0;
      let apCount = 0;

      const arCsvMap = arCsvMappings.length ? mappingsToColumnMap(arCsvMappings) : undefined;
      const apCsvMap = apCsvMappings.length ? mappingsToColumnMap(apCsvMappings) : undefined;
      if (arCsvFile && apCsvFile) {
        last = await api.commitPaymentCsv(arCsvFile, csvTake, "ar", "all", arCsvMap);
        arCount = last.salesInvoiceCount;
        last = await api.commitPaymentCsv(apCsvFile, csvTake, "ap", "none", apCsvMap);
        apCount = last.purchaseInvoiceCount;
        parts.push(`CSV AR ${arCount}`, `CSV AP ${apCount}`);
      } else if (arCsvFile) {
        last = await api.commitPaymentCsv(arCsvFile, csvTake, "ar", "side", arCsvMap);
        arCount = last.salesInvoiceCount;
        parts.push(`CSV AR ${arCount}`);
      } else if (apCsvFile) {
        last = await api.commitPaymentCsv(apCsvFile, csvTake, "ap", "side", apCsvMap);
        apCount = last.purchaseInvoiceCount;
        parts.push(`CSV AP ${apCount}`);
      }

      if (last) setLastBatch(last);
      refreshStatus();

      if (arCount + apCount === 0) {
        setError(
          "Import finished but loaded 0 invoices. Use a payment CSV with Document_No, party, Amount, Doc_Date, Net_Due_Date (or remap columns).",
        );
        setMessage(null);
      } else {
        notifyForecastRun();
        setMessage(
          `Imported: ${parts.join(" · ")}. Prior live data archived for history. Forecast rebuilt.`,
        );
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : "Import failed");
    } finally {
      setBusy(false);
    }
  }

  const activeLabel =
    status?.activeSource === "PaymentHistoryCsv"
      ? "Payment CSV"
      : status?.activeSource === "MockBusinessCentral"
        ? "Demo mock"
        : "None";

  const canRemoveDataset =
    !!status?.activeSource && status.activeSource !== "None";

  return (
    <div>
      <PageHeader
        title="Data Sources"
        description="Download AR/AP CSVs from your ERP, then upload them here. Re-imports archive the previous live dataset so you can compare cashflow over time."
      />

      <Panel className="mb-5 p-4">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <p className="text-[10px] uppercase tracking-[0.12em] text-muted">Active source</p>
            <div className="mt-1 flex flex-wrap items-center gap-2">
              <Badge tone={status?.activeSource && status.activeSource !== "None" ? "success" : "neutral"}>
                {activeLabel}
              </Badge>
              {status?.csvConnected ? (
                <span className="text-sm text-muted">
                  {[
                    status.csvArFileName ? `AR · ${status.csvArFileName}` : null,
                    status.csvApFileName ? `AP · ${status.csvApFileName}` : null,
                    !status.csvArFileName && !status.csvApFileName
                      ? (status.csvFileName ?? "Dataset.csv")
                      : null,
                    `AR ${status.csvArCount}`,
                    `AP ${status.csvApCount}`,
                  ]
                    .filter(Boolean)
                    .join(" · ")}
                </span>
              ) : null}
            </div>
          </div>
          {canRemoveDataset ? (
            <Button variant="secondary" disabled={busy} onClick={disconnectDataset}>
              Remove live dataset
            </Button>
          ) : null}
        </div>
      </Panel>

      {error ? (
        <div className="mb-4">
          <ErrorState message={error} />
        </div>
      ) : null}
      {message ? (
        <p className="mb-4 rounded-md border border-emerald-200 bg-emerald-50 px-3 py-2 text-sm text-success">
          {message}
        </p>
      ) : null}

      <Panel className="p-5">
        <div className="mb-1 flex flex-wrap items-center gap-2">
          <h2 className="font-display text-lg font-semibold">Receivables & payables (CSV)</h2>
          {status?.csvConnected ? <Badge tone="success">In use</Badge> : null}
        </div>
        <p className="mt-1 text-sm text-muted">
          Upload a payment-history CSV per side. AR and AP stay independent — importing one side
          replaces only that side&apos;s live rows (prior rows are archived).
        </p>
        <div className="mt-3 flex flex-wrap items-end gap-3">
          <label className="block text-sm">
            CSV max invoices (per side)
            <input
              type="number"
              min={50}
              max={2000}
              className="mt-1 w-40 rounded-md border border-border px-3 py-1.5"
              value={csvTake}
              onChange={(e) => setCsvTake(Number(e.target.value) || 400)}
            />
          </label>
        </div>
        <div className="mt-4 grid gap-6 lg:grid-cols-2">
          <CsvSidePanel
            title="Receivables (AR)"
            hint="Payment CSV — loads receivables only"
            busy={busy}
            csvFile={arCsvFile}
            csvCandidateCount={arCsvPreview?.arCandidateCount}
            csvRowCount={arCsvPreview?.rowCount}
            csvNotes={arCsvPreview?.classificationNotes ?? []}
            csvPreview={arCsvPreview}
            csvMappings={arCsvMappings}
            connected={(status?.csvArCount ?? 0) > 0}
            connectedCount={status?.csvArCount}
            onCsvFile={(f) => {
              setArCsvFile(f);
              setArCsvPreview(null);
              setArCsvMappings([]);
            }}
            onCsvPreview={() => previewCsv("ar", null)}
            onCsvMappingsChange={setArCsvMappings}
            onCsvRefresh={() => previewCsv("ar")}
          />
          <CsvSidePanel
            title="Payables (AP)"
            hint="Payment CSV — loads payables only"
            busy={busy}
            csvFile={apCsvFile}
            csvCandidateCount={apCsvPreview?.apCandidateCount}
            csvRowCount={apCsvPreview?.rowCount}
            csvNotes={apCsvPreview?.classificationNotes ?? []}
            csvPreview={apCsvPreview}
            csvMappings={apCsvMappings}
            connected={(status?.csvApCount ?? 0) > 0}
            connectedCount={status?.csvApCount}
            onCsvFile={(f) => {
              setApCsvFile(f);
              setApCsvPreview(null);
              setApCsvMappings([]);
            }}
            onCsvPreview={() => previewCsv("ap", null)}
            onCsvMappingsChange={setApCsvMappings}
            onCsvRefresh={() => previewCsv("ap")}
          />
        </div>

        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-md border border-border bg-surface px-4 py-3">
          <p className="text-sm text-muted">
            {[
              arCsvFile ? `AR · ${arCsvFile.name}` : null,
              apCsvFile ? `AP · ${apCsvFile.name}` : null,
            ]
              .filter(Boolean)
              .join(" · ") || "Choose CSVs in Receivables and/or Payables, then import."}
          </p>
          <Button disabled={busy || (!arCsvFile && !apCsvFile)} onClick={importSelected}>
            {busy ? "Importing…" : "Import"}
          </Button>
        </div>
      </Panel>

      {lastBatch ? (
        <Panel className="mt-4 p-4 text-sm">
          <p className="font-medium">Last import batch</p>
          <p className="text-muted">
            {lastBatch.source} · {lastBatch.status} · AR {lastBatch.salesInvoiceCount} · AP{" "}
            {lastBatch.purchaseInvoiceCount}
          </p>
          <p className="mt-1 text-muted">{lastBatch.message}</p>
          <p className="mt-2 text-xs text-muted">
            Next: review AR/AP, then Run forecast. See Storage for import history. API: {apiBaseUrl}
          </p>
        </Panel>
      ) : null}
    </div>
  );
}

function CsvSidePanel({
  title,
  hint,
  busy,
  csvFile,
  csvCandidateCount,
  csvRowCount,
  csvNotes,
  csvPreview,
  csvMappings,
  connected,
  connectedCount,
  onCsvFile,
  onCsvPreview,
  onCsvMappingsChange,
  onCsvRefresh,
}: {
  title: string;
  hint: string;
  busy: boolean;
  csvFile: File | null;
  csvCandidateCount?: number;
  csvRowCount?: number;
  csvNotes: string[];
  csvPreview: PaymentCsvPreviewResult | null;
  csvMappings: FieldMappingDto[];
  connected: boolean;
  connectedCount?: number;
  onCsvFile: (f: File | null) => void;
  onCsvPreview: () => void;
  onCsvMappingsChange: (next: FieldMappingDto[]) => void;
  onCsvRefresh: () => void;
}) {
  const [csvActiveField, setCsvActiveField] = useState<string | null>(null);

  useEffect(() => {
    if (!csvMappings.length) {
      setCsvActiveField(null);
      return;
    }
    if (!csvActiveField || !csvMappings.some((m) => m.targetField === csvActiveField)) {
      const firstMissing = csvMappings.find((m) => m.required && !m.mapped);
      setCsvActiveField(firstMissing?.targetField ?? csvMappings[0]?.targetField ?? null);
    }
  }, [csvMappings, csvActiveField]);

  const csvMappedHeaders = (csvMappings.length ? csvMappings : csvPreview?.mappings ?? [])
    .filter((m) => m.sourceColumn)
    .map((m) => m.sourceColumn as string);

  const csvActiveHeader =
    csvActiveField != null
      ? csvMappings.find((m) => m.targetField === csvActiveField)?.sourceColumn ?? null
      : null;

  function setCsvSource(targetField: string, sourceColumn: string | null) {
    setCsvActiveField(targetField);
    onCsvMappingsChange(
      applyMappingSource(csvMappings, targetField, sourceColumn, csvPreview?.sampleRows?.[0]),
    );
  }

  return (
    <div className="rounded-md border border-border bg-surface p-4">
      <h3 className="font-medium">{title}</h3>
      <p className="mt-1 text-xs text-muted">{hint}</p>

      <p className="mt-4 text-[10px] uppercase tracking-[0.12em] text-muted">Payment history CSV</p>
      <div className="mt-2 flex flex-wrap gap-2">
        <label className="inline-flex cursor-pointer items-center rounded-md border border-border bg-surface-2 px-3 py-1.5 text-sm">
          Choose .csv
          <input
            type="file"
            accept=".csv,text/csv"
            className="hidden"
            onChange={(e) => onCsvFile(e.target.files?.[0] ?? null)}
          />
        </label>
        <Button variant="secondary" disabled={busy || !csvFile} onClick={onCsvPreview}>
          Preview mapping
        </Button>
        {csvPreview ? (
          <Button variant="secondary" disabled={busy || !csvFile} onClick={onCsvRefresh}>
            Re-check mapping
          </Button>
        ) : null}
      </div>
      {csvFile ? <p className="mt-2 text-xs text-muted">{csvFile.name}</p> : null}
      {connected ? (
        <p className="mt-2 text-xs text-success">
          Connected · {connectedCount?.toLocaleString() ?? 0} invoices
        </p>
      ) : null}
      {csvCandidateCount != null ? (
        <div className="mt-2 text-xs">
          <p className="text-muted">
            {csvCandidateCount.toLocaleString()} candidates
            {csvRowCount != null ? ` · ${csvRowCount.toLocaleString()} file rows` : ""}
          </p>
          {csvNotes.length ? (
            <ul className="mt-1 list-disc space-y-1 pl-4 text-muted">
              {csvNotes.map((n) => (
                <li key={n}>{n}</li>
              ))}
            </ul>
          ) : null}
        </div>
      ) : null}
      {csvPreview ? (
        <>
          <SqlResultsGrid
            title={csvFile?.name ?? "payment.csv"}
            subtitle={`SELECT TOP ${(csvPreview.sampleRows ?? []).length || 5} * · ${(csvPreview.rowCount ?? 0).toLocaleString()} file rows`}
            headers={csvPreview.headers ?? []}
            rows={csvPreview.sampleRows ?? []}
            mappedHeaders={csvMappedHeaders}
            activeHeader={csvActiveHeader}
            onHeaderClick={(header) => {
              if (!csvActiveField) return;
              setCsvSource(csvActiveField, header);
            }}
            emptyHint="Preview returned no sample rows."
          />
          {csvPreview.errors?.length ? (
            <ul className="mt-2 list-disc space-y-1 pl-4 text-xs text-danger">
              {csvPreview.errors.map((e) => (
                <li key={e}>{e}</li>
              ))}
            </ul>
          ) : null}
          <FieldMappingPanel
            title="CSV columns → cashflow"
            description={
              csvActiveField
                ? `Selected: ${csvActiveField}. Click a column header above, or pick from the dropdown — Import uses this map.`
                : "Pick a cashflow field, then click a column header (or use the dropdown)."
            }
            mappings={csvMappings}
            headers={csvPreview.headers ?? []}
            editable
            activeField={csvActiveField}
            onActiveFieldChange={setCsvActiveField}
            onSourceChange={setCsvSource}
            emptyHint="Choose a CSV and hit Preview mapping to see column → cashflow links."
          />
        </>
      ) : (
        <FieldMappingPanel
          title="CSV columns → cashflow"
          description="Shows file headers linked into cashflow — remap before Import"
          mappings={[]}
          emptyHint="Choose a CSV and hit Preview mapping to see column → cashflow links."
        />
      )}
    </div>
  );
}
