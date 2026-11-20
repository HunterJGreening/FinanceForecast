"use client";

import { useCallback, useEffect, useState } from "react";
import {
  api,
  apiBaseUrl,
  BcFieldMapResponse,
  BusinessCentralSettingsDto,
  DataSourceStatusDto,
  demoUser,
  ExcelImportClientOptions,
  ExcelPreviewResult,
  FieldMappingDto,
  ImportBatch,
  mappingsToColumnMap,
  PaymentCsvPreviewResult,
} from "@/lib/api";
import { cn } from "@/lib/utils";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { ExcelMappingEditor } from "@/components/excel-mapping-editor";
import { applyMappingSource, FieldMappingPanel } from "@/components/field-mapping-panel";
import { SqlResultsGrid } from "@/components/sql-results-grid";
import { ErrorState, PageHeader, Panel } from "@/components/ui/panel";
import { notifyDatasetCleared, notifyForecastRun } from "@/lib/dataset-events";

type Mode = "bc" | "excel";

export default function DataSourcesPage() {
  const [mode, setMode] = useState<Mode>("excel");
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const [status, setStatus] = useState<DataSourceStatusDto | null>(null);
  const [settings, setSettings] = useState<BusinessCentralSettingsDto | null>(null);
  const [tenantId, setTenantId] = useState("");
  const [environment, setEnvironment] = useState("production");
  const [companyId, setCompanyId] = useState("");
  const [clientId, setClientId] = useState("");
  const [clientSecret, setClientSecret] = useState("");

  const [arFile, setArFile] = useState<File | null>(null);
  const [apFile, setApFile] = useState<File | null>(null);
  const [arCsvFile, setArCsvFile] = useState<File | null>(null);
  const [apCsvFile, setApCsvFile] = useState<File | null>(null);
  const [arPreview, setArPreview] = useState<ExcelPreviewResult | null>(null);
  const [apPreview, setApPreview] = useState<ExcelPreviewResult | null>(null);
  const [arMappings, setArMappings] = useState<FieldMappingDto[]>([]);
  const [apMappings, setApMappings] = useState<FieldMappingDto[]>([]);
  const [arCsvPreview, setArCsvPreview] = useState<PaymentCsvPreviewResult | null>(null);
  const [apCsvPreview, setApCsvPreview] = useState<PaymentCsvPreviewResult | null>(null);
  const [arCsvMappings, setArCsvMappings] = useState<FieldMappingDto[]>([]);
  const [apCsvMappings, setApCsvMappings] = useState<FieldMappingDto[]>([]);
  const [csvTake, setCsvTake] = useState(400);
  const [lastBatch, setLastBatch] = useState<ImportBatch | null>(null);
  const [bcFieldMap, setBcFieldMap] = useState<BcFieldMapResponse | null>(null);

  const refreshStatus = useCallback(() => {
    api.dataSourceStatus().then(setStatus).catch(() => undefined);
  }, []);

  useEffect(() => {
    refreshStatus();
    api
      .getBcSettings()
      .then((s) => {
        setSettings(s);
        setTenantId(s.tenantId);
        setEnvironment(s.environment || "production");
        setCompanyId(s.companyId);
        setClientId(s.clientId);
      })
      .catch(() => undefined);
    api.bcFieldMap().then(setBcFieldMap).catch(() => undefined);
  }, [refreshStatus]);

  async function saveBc() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const saved = await api.saveBcSettings({
        tenantId,
        environment,
        companyId,
        clientId,
        clientSecret: clientSecret || undefined,
      });
      setSettings(saved);
      setClientSecret("");
      setMessage("Business Central settings saved.");
      refreshStatus();
    } catch (e) {
      setError(e instanceof Error ? e.message : "Save failed");
    } finally {
      setBusy(false);
    }
  }

  async function testBc() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const result = await api.testBc();
      if (result.ok) setMessage(result.message);
      else setError(result.message);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Test failed");
    } finally {
      setBusy(false);
    }
  }

  async function importBc() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const batch = await api.importBc();
      setLastBatch(batch);
      setMessage(
        `Business Central imported (prior dataset cleared): ${batch.salesInvoiceCount} AR, ${batch.purchaseInvoiceCount} AP. Forecast rebuilt.`,
      );
      notifyForecastRun();
      refreshStatus();
    } catch (e) {
      setError(e instanceof Error ? e.message : "BC import failed");
    } finally {
      setBusy(false);
    }
  }

  async function disconnectBc() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      const next = await api.disconnectBc();
      setStatus(next);
      setSettings({
        tenantId: "",
        environment: "production",
        companyId: "",
        clientId: "",
        hasClientSecret: false,
      });
      setTenantId("");
      setEnvironment("production");
      setCompanyId("");
      setClientId("");
      setClientSecret("");
      notifyDatasetCleared();
      setLastBatch(null);
      setMessage("Business Central disconnected — credentials and loaded data cleared.");
    } catch (e) {
      setError(e instanceof Error ? e.message : "Disconnect failed");
    } finally {
      setBusy(false);
    }
  }

  async function disconnectDataset() {
    setBusy(true);
    setError(null);
    setMessage(null);
    try {
      // Clears AR/AP, forecasts, hist, import batches — works for CSV or Excel.
      const next = await api.disconnectCsv();
      setStatus(next);
      setLastBatch(null);
      setArCsvFile(null);
      setApCsvFile(null);
      setArCsvPreview(null);
      setApCsvPreview(null);
      setArCsvMappings([]);
      setApCsvMappings([]);
      setArFile(null);
      setApFile(null);
      setArPreview(null);
      setApPreview(null);
      setArMappings([]);
      setApMappings([]);
      notifyDatasetCleared();
      setMessage("Dataset removed — AR, AP, forecasts, and import history cleared.");
    } catch (e) {
      setError(e instanceof Error ? e.message : "Disconnect failed");
    } finally {
      setBusy(false);
    }
  }

  function excelOptionsFor(
    kind: "ar" | "ap",
    overrides?: Partial<ExcelImportClientOptions> & { includeMappings?: boolean },
  ): ExcelImportClientOptions {
    const preview = kind === "ar" ? arPreview : apPreview;
    const mappings = kind === "ar" ? arMappings : apMappings;
    const includeMappings = overrides?.includeMappings ?? true;
    return {
      sheetName: overrides?.sheetName ?? preview?.selectedSheet ?? undefined,
      headerRow: overrides?.headerRow ?? preview?.headerRow ?? 1,
      mappings:
        includeMappings && mappings.length
          ? mappingsToColumnMap(mappings)
          : overrides?.mappings ?? undefined,
    };
  }

  async function preview(
    kind: "ar" | "ap",
    file: File | null,
    options?: ExcelImportClientOptions,
  ) {
    if (!file) return;
    setBusy(true);
    setError(null);
    try {
      const result = await api.previewExcel(kind, file, options);
      if (kind === "ar") {
        setArPreview(result);
        setArMappings(result.mappings ?? []);
      } else {
        setApPreview(result);
        setApMappings(result.mappings ?? []);
      }
      if (result.errors.length) setError(result.errors.join("; "));
      else setError(null);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Preview failed");
    } finally {
      setBusy(false);
    }
  }

  async function previewCsv(
    side: "ar" | "ap",
    mappingsOverride?: FieldMappingDto[] | null,
  ) {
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
    if (!arCsvFile && !apCsvFile && !arFile && !apFile) {
      setError("Choose a CSV and/or Excel file in Receivables or Payables first.");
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

      // Separate AR / AP CSV panels — each file maps only to its side.
      const arCsvMap = arCsvMappings.length ? mappingsToColumnMap(arCsvMappings) : undefined;
      const apCsvMap = apCsvMappings.length ? mappingsToColumnMap(apCsvMappings) : undefined;
      if (arCsvFile || apCsvFile) {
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
      }

      // Excel workbooks are independent of CSV; AR then AP keeps the other side.
      if (arFile) {
        last = await api.commitExcel("ar", arFile, excelOptionsFor("ar"));
        arCount = last.salesInvoiceCount;
        parts.push(`Excel AR ${arCount}`);
      }
      if (apFile) {
        last = await api.commitExcel("ap", apFile, excelOptionsFor("ap"));
        apCount = last.purchaseInvoiceCount;
        parts.push(`Excel AP ${apCount}`);
      }

      if (last) setLastBatch(last);
      refreshStatus();

      if (arCount + apCount === 0) {
        setError(
          "Import finished but loaded 0 AR/AP invoices. Use a payment CSV (Document_No, Cust_Num, Amount, Doc_Date, Net_Due_Date) or an Excel template in the matching panel.",
        );
        setMessage(null);
      } else {
        notifyForecastRun();
        setMessage(`Imported: ${parts.join(" · ")}. Forecast rebuilt automatically.`);
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : "Import failed");
    } finally {
      setBusy(false);
    }
  }

  function downloadTemplate(kind: "ar" | "ap") {
    fetch(api.excelTemplateUrl(kind), { headers: { "X-Demo-User": demoUser } })
      .then((r) => r.blob())
      .then((blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = kind === "ar" ? "ar-receivables-template.xlsx" : "ap-payables-template.xlsx";
        a.click();
        URL.revokeObjectURL(url);
      })
      .catch((e) => setError(String(e)));
  }

  const activeLabel =
    status?.activeSource === "PaymentHistoryCsv"
      ? "Payment CSV"
      : status?.activeSource === "BusinessCentral"
        ? "Business Central"
        : status?.activeSource === "ExcelUpload"
          ? "Excel"
          : status?.activeSource === "MockBusinessCentral"
            ? "Demo mock"
            : "None";

  const canRemoveDataset =
    !!status?.activeSource &&
    status.activeSource !== "None" &&
    status.activeSource !== "BusinessCentral";

  return (
    <div>
      <PageHeader
        title="Data Sources"
        description="Connect one source at a time. Each new CSV, Excel, or Business Central import clears the previous dataset first."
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
              {status?.activeSource === "ExcelUpload" && status?.latestBatch ? (
                <span className="text-sm text-muted">
                  AR {status.latestBatch.salesInvoiceCount} · AP {status.latestBatch.purchaseInvoiceCount}
                </span>
              ) : null}
              {status?.bcConfigured ? (
                <span className="text-sm text-muted">
                  BC {status.bcConnected ? "connected" : "configured"}
                  {status.bcTenantId ? ` · ${status.bcTenantId.slice(0, 8)}…` : ""}
                </span>
              ) : null}
            </div>
          </div>
          <div className="flex flex-wrap gap-2">
            {canRemoveDataset ? (
              <Button variant="secondary" disabled={busy} onClick={disconnectDataset}>
                Remove {activeLabel === "None" ? "dataset" : activeLabel}
              </Button>
            ) : null}
            {status?.bcConfigured || status?.bcConnected ? (
              <Button variant="secondary" disabled={busy} onClick={disconnectBc}>
                Disconnect Business Central
              </Button>
            ) : null}
          </div>
        </div>
      </Panel>

      <div className="mb-5 flex flex-wrap gap-2">
        <button
          type="button"
          onClick={() => setMode("excel")}
          className={cn(
            "rounded-md px-3 py-1.5 text-sm",
            mode === "excel" ? "bg-accent text-white" : "border border-border bg-surface-2 text-muted",
          )}
        >
          Excel / CSV
        </button>
        <button
          type="button"
          onClick={() => setMode("bc")}
          className={cn(
            "rounded-md px-3 py-1.5 text-sm",
            mode === "bc" ? "bg-accent text-white" : "border border-border bg-surface-2 text-muted",
          )}
        >
          Business Central
        </button>
      </div>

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

      {mode === "excel" ? (
        <Panel className="p-5">
          <div className="mb-1 flex flex-wrap items-center gap-2">
            <h2 className="font-display text-lg font-semibold">Receivables & payables</h2>
            {status?.csvConnected || status?.activeSource === "ExcelUpload" ? (
              <Badge tone="success">In use</Badge>
            ) : null}
          </div>
          <p className="mt-1 text-sm text-muted">
            Choose a CSV or Excel file in each panel — AR and AP stay independent. Importing one side
            replaces only that side.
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
            {canRemoveDataset ? (
              <Button variant="secondary" disabled={busy} onClick={disconnectDataset}>
                Remove dataset
              </Button>
            ) : null}
          </div>
          <div className="mt-4 grid gap-6 lg:grid-cols-2">
            <ImportSidePanel
              title="Receivables (AR)"
              csvHint="Payment CSV or Excel — loads receivables only"
              busy={busy}
              csvFile={arCsvFile}
              excelFile={arFile}
              csvCandidateCount={arCsvPreview?.arCandidateCount}
              csvRowCount={arCsvPreview?.rowCount}
              csvNotes={arCsvPreview?.classificationNotes ?? []}
              csvPreview={arCsvPreview}
              csvMappings={arCsvMappings}
              excelPreview={arPreview}
              excelMappings={arMappings}
              connected={(status?.csvArCount ?? 0) > 0 || (status?.latestBatch?.salesInvoiceCount ?? 0) > 0}
              connectedCount={status?.csvArCount}
              onCsvFile={(f) => {
                setArCsvFile(f);
                setArCsvPreview(null);
                setArCsvMappings([]);
              }}
              onExcelFile={(f) => {
                setArFile(f);
                setArPreview(null);
                setArMappings([]);
              }}
              onCsvPreview={() => previewCsv("ar", null)}
              onCsvMappingsChange={setArCsvMappings}
              onCsvRefresh={() => previewCsv("ar")}
              onExcelPreview={() => preview("ar", arFile)}
              onExcelMappingsChange={setArMappings}
              onExcelSheetOrHeaderChange={(sheetName, headerRow) =>
                preview("ar", arFile, {
                  sheetName,
                  headerRow,
                  mappings: undefined,
                })
              }
              onExcelRefreshSamples={() =>
                preview("ar", arFile, excelOptionsFor("ar", { includeMappings: true }))
              }
            />
            <ImportSidePanel
              title="Payables (AP)"
              csvHint="Payment CSV or Excel — loads payables only"
              busy={busy}
              csvFile={apCsvFile}
              excelFile={apFile}
              csvCandidateCount={apCsvPreview?.apCandidateCount}
              csvRowCount={apCsvPreview?.rowCount}
              csvNotes={apCsvPreview?.classificationNotes ?? []}
              csvPreview={apCsvPreview}
              csvMappings={apCsvMappings}
              excelPreview={apPreview}
              excelMappings={apMappings}
              connected={(status?.csvApCount ?? 0) > 0 || (status?.latestBatch?.purchaseInvoiceCount ?? 0) > 0}
              connectedCount={status?.csvApCount}
              onCsvFile={(f) => {
                setApCsvFile(f);
                setApCsvPreview(null);
                setApCsvMappings([]);
              }}
              onExcelFile={(f) => {
                setApFile(f);
                setApPreview(null);
                setApMappings([]);
              }}
              onCsvPreview={() => previewCsv("ap", null)}
              onCsvMappingsChange={setApCsvMappings}
              onCsvRefresh={() => previewCsv("ap")}
              onExcelPreview={() => preview("ap", apFile)}
              onExcelMappingsChange={setApMappings}
              onExcelSheetOrHeaderChange={(sheetName, headerRow) =>
                preview("ap", apFile, {
                  sheetName,
                  headerRow,
                  mappings: undefined,
                })
              }
              onExcelRefreshSamples={() =>
                preview("ap", apFile, excelOptionsFor("ap", { includeMappings: true }))
              }
            />
          </div>

          <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-md border border-border bg-surface px-4 py-3">
            <p className="text-sm text-muted">
              {[
                arCsvFile ? `AR CSV · ${arCsvFile.name}` : null,
                apCsvFile ? `AP CSV · ${apCsvFile.name}` : null,
                arFile ? `AR Excel · ${arFile.name}` : null,
                apFile ? `AP Excel · ${apFile.name}` : null,
              ]
                .filter(Boolean)
                .join(" · ") || "Choose files in Receivables and/or Payables, then import."}
            </p>
            <Button
              disabled={busy || (!arCsvFile && !apCsvFile && !arFile && !apFile)}
              onClick={importSelected}
            >
              {busy ? "Importing…" : "Import"}
            </Button>
          </div>

          <div className="mt-6 rounded-md border border-border bg-surface p-4">
            <p className="text-[10px] uppercase tracking-[0.12em] text-muted">Excel templates</p>
            <p className="mt-1 text-sm text-muted">
              Download blank AR / AP workbooks, fill columns, then choose them above and hit Import.
              After you Run forecast (data ribbon), use Cashflow → Push. It follows the header data source:
              AR and AP payment CSVs are each updated in place, and an Excel source gets due dates,
              amounts, and the category cashflow sheet.
            </p>
            <div className="mt-3 grid gap-3 sm:grid-cols-2">
              <div className="flex flex-wrap items-center justify-between gap-2 rounded-md border border-border bg-surface-2 px-3 py-2.5">
                <div>
                  <p className="text-sm font-medium">Receivables (AR)</p>
                  <p className="text-xs text-muted">ar-receivables-template.xlsx</p>
                </div>
                <Button variant="secondary" onClick={() => downloadTemplate("ar")}>
                  Download template
                </Button>
              </div>
              <div className="flex flex-wrap items-center justify-between gap-2 rounded-md border border-border bg-surface-2 px-3 py-2.5">
                <div>
                  <p className="text-sm font-medium">Payables (AP)</p>
                  <p className="text-xs text-muted">ap-payables-template.xlsx</p>
                </div>
                <Button variant="secondary" onClick={() => downloadTemplate("ap")}>
                  Download template
                </Button>
              </div>
            </div>
          </div>
        </Panel>
      ) : (
        <Panel className="p-5">
          <div className="mb-3 flex flex-wrap items-center gap-2">
            <h2 className="font-display text-lg font-semibold">Business Central connection</h2>
            {status?.bcConnected ? <Badge tone="success">In use</Badge> : null}
            {settings?.hasClientSecret ? <Badge tone="success">Secret configured</Badge> : <Badge tone="warning">No secret</Badge>}
          </div>
          <p className="mb-4 text-sm text-muted">
            Entra app registration with Business Central API permission. Import replaces the current
            dataset. Disconnect clears saved credentials. Before you import, review how BC fields
            connect into the 13-week cashflow.
          </p>
          {bcFieldMap ? (
            <div className="mb-4 space-y-3">
              <p className="text-sm text-muted">{bcFieldMap.description}</p>
              <FieldMappingPanel
                title="salesInvoices → AR cashflow"
                description="Open sales invoices from Business Central"
                mappings={bcFieldMap.salesInvoiceMappings}
              />
              <FieldMappingPanel
                title="purchaseInvoices → AP cashflow"
                description="Open purchase invoices from Business Central"
                mappings={bcFieldMap.purchaseInvoiceMappings}
              />
            </div>
          ) : null}
          <div className="grid gap-3 md:grid-cols-2">
            <Field label="Tenant ID" value={tenantId} onChange={setTenantId} />
            <Field label="Environment" value={environment} onChange={setEnvironment} placeholder="production" />
            <Field label="Company ID" value={companyId} onChange={setCompanyId} />
            <Field label="Client ID" value={clientId} onChange={setClientId} />
            <label className="block text-sm md:col-span-2">
              Client secret {settings?.hasClientSecret ? "(leave blank to keep existing)" : ""}
              <input
                type="password"
                className="mt-1 w-full rounded-md border border-border px-3 py-2"
                value={clientSecret}
                onChange={(e) => setClientSecret(e.target.value)}
                autoComplete="off"
              />
            </label>
          </div>
          <div className="mt-4 flex flex-wrap gap-2">
            <Button disabled={busy} onClick={saveBc}>
              Save settings
            </Button>
            <Button variant="secondary" disabled={busy} onClick={testBc}>
              Test connection
            </Button>
            <Button variant="secondary" disabled={busy} onClick={importBc}>
              Import from Business Central
            </Button>
            <Button variant="secondary" disabled={busy} onClick={disconnectBc}>
              Disconnect
            </Button>
          </div>
        </Panel>
      )}

      {lastBatch ? (
        <Panel className="mt-4 p-4 text-sm">
          <p className="font-medium">Last import batch</p>
          <p className="text-muted">
            {lastBatch.source} · {lastBatch.status} · AR {lastBatch.salesInvoiceCount} · AP{" "}
            {lastBatch.purchaseInvoiceCount}
          </p>
          <p className="mt-1 text-muted">{lastBatch.message}</p>
          <p className="mt-2 text-xs text-muted">
            Next: review AR/AP, then data ribbon → Run forecast. API base:{" "}
            {apiBaseUrl}
          </p>
        </Panel>
      ) : null}
    </div>
  );
}

function Field({
  label,
  value,
  onChange,
  placeholder,
}: {
  label: string;
  value: string;
  onChange: (v: string) => void;
  placeholder?: string;
}) {
  return (
    <label className="block text-sm">
      {label}
      <input
        className="mt-1 w-full rounded-md border border-border px-3 py-2"
        value={value}
        placeholder={placeholder}
        onChange={(e) => onChange(e.target.value)}
      />
    </label>
  );
}

function ImportSidePanel({
  title,
  csvHint,
  busy,
  csvFile,
  excelFile,
  csvCandidateCount,
  csvRowCount,
  csvNotes,
  csvPreview,
  csvMappings,
  excelPreview,
  excelMappings,
  connected,
  connectedCount,
  onCsvFile,
  onExcelFile,
  onCsvPreview,
  onCsvMappingsChange,
  onCsvRefresh,
  onExcelPreview,
  onExcelMappingsChange,
  onExcelSheetOrHeaderChange,
  onExcelRefreshSamples,
}: {
  title: string;
  csvHint: string;
  busy: boolean;
  csvFile: File | null;
  excelFile: File | null;
  csvCandidateCount?: number;
  csvRowCount?: number;
  csvNotes: string[];
  csvPreview: PaymentCsvPreviewResult | null;
  csvMappings: FieldMappingDto[];
  excelPreview: ExcelPreviewResult | null;
  excelMappings: FieldMappingDto[];
  connected: boolean;
  connectedCount?: number;
  onCsvFile: (f: File | null) => void;
  onExcelFile: (f: File | null) => void;
  onCsvPreview: () => void;
  onCsvMappingsChange: (next: FieldMappingDto[]) => void;
  onCsvRefresh: () => void;
  onExcelPreview: () => void;
  onExcelMappingsChange: (next: FieldMappingDto[]) => void;
  onExcelSheetOrHeaderChange: (sheetName: string, headerRow: number) => void;
  onExcelRefreshSamples: () => void;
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
      <p className="mt-1 text-xs text-muted">{csvHint}</p>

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

      <div className="my-4 border-t border-border" />

      <p className="text-[10px] uppercase tracking-[0.12em] text-muted">Excel workbook</p>
      <div className="mt-2 flex flex-wrap gap-2">
        <label className="inline-flex cursor-pointer items-center rounded-md border border-border bg-surface-2 px-3 py-1.5 text-sm">
          Choose .xlsx
          <input
            type="file"
            accept=".xlsx,.xlsm"
            className="hidden"
            onChange={(e) => onExcelFile(e.target.files?.[0] ?? null)}
          />
        </label>
        <Button variant="secondary" disabled={busy || !excelFile} onClick={onExcelPreview}>
          Preview mapping
        </Button>
      </div>
      {excelFile ? <p className="mt-2 text-xs text-muted">{excelFile.name}</p> : null}
      {excelPreview ? (
        <ExcelMappingEditor
          preview={excelPreview}
          mappings={excelMappings}
          onMappingsChange={onExcelMappingsChange}
          onSheetOrHeaderChange={onExcelSheetOrHeaderChange}
          onRefreshSamples={onExcelRefreshSamples}
          busy={busy}
        />
      ) : (
        <FieldMappingPanel
          title="Excel columns → cashflow"
          description="Opens a sheet grid and lets you remap headers before import"
          mappings={[]}
          emptyHint="Choose an Excel file and hit Preview mapping to see column → cashflow links."
        />
      )}
    </div>
  );
}
