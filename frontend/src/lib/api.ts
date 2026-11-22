const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5289";

export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message);
  }
}

export function authHeaders(): Record<string, string> {
  if (typeof window === "undefined") return {};
  try {
    const raw = localStorage.getItem("dfh.auth.session");
    if (!raw) return {};
    const parsed = JSON.parse(raw) as { token?: string };
    if (!parsed?.token) return {};
    return { Authorization: `Bearer ${parsed.token}` };
  } catch {
    return {};
  }
}

async function parseErrorMessage(res: Response): Promise<string> {
  const text = await res.text();
  if (!text) return res.statusText;
  try {
    const json = JSON.parse(text) as { message?: string; title?: string; detail?: string };
    return json.message || json.detail || json.title || text;
  } catch {
    return text;
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
    ...authHeaders(),
  };
  if (init?.headers) {
    Object.assign(headers, init.headers as Record<string, string>);
  }

  const res = await fetch(`${API_URL}${path}`, {
    ...init,
    headers,
    cache: "no-store",
  });

  if (!res.ok) {
    throw new ApiError(res.status, await parseErrorMessage(res));
  }

  if (res.status === 204) return undefined as T;
  return res.json() as Promise<T>;
}

export type AuthTokenResponse = {
  token: string;
  userId: string;
  email: string;
  displayName: string;
  phoneNumber?: string | null;
  subscriptionPlan: string;
};

export type AuthMeResponse = {
  id: string;
  email: string;
  displayName: string;
  phoneNumber?: string | null;
  subscriptionPlan: string;
  paymentMethod?: {
    brand?: string | null;
    last4?: string | null;
    expMonth?: number | null;
    expYear?: number | null;
    billingName?: string | null;
  } | null;
};

export type ReviewStatus = "Pending" | "Accepted" | "Flagged";
export type ForecastScenario = "Conservative" | "Expected" | "Growth";
export type ForecastFlow = "Inflow" | "Outflow" | "Cash";
export type ForecastCategory = "Revenue" | "Expense" | "Cash" | "AR" | "AP";

export interface ImportBatch {
  id: string;
  startedAt: string;
  completedAt?: string;
  status: string;
  source: string;
  customerCount: number;
  vendorCount: number;
  salesInvoiceCount: number;
  purchaseInvoiceCount: number;
  glEntryCount: number;
  message?: string;
}

export interface ArOpenItem {
  id: string;
  invoiceNumber: string;
  customerExternalId: string;
  customerName: string;
  invoiceDate: string;
  dueDate: string;
  amount: number;
  remainingAmount: number;
  daysOutstanding: number;
  daysUntilDue: number;
  reviewStatus: ReviewStatus;
  insightJson: string;
  sourceType: string;
  sourceId: string;
  expectedReceiptDate?: string | null;
  includeStatus: string;
  lineItemKey: string;
  cashDate: string;
  weekNumber: number | null;
  inForecast: boolean;
  currency?: string | null;
  fxRateToAud?: number | null;
  outstandingAud?: number | null;
  fxStatus?: string | null;
  country?: string | null;
}

export interface ApOpenItem {
  id: string;
  invoiceNumber: string;
  vendorExternalId: string;
  vendorName: string;
  invoiceDate: string;
  dueDate: string;
  amount: number;
  remainingAmount: number;
  daysOutstanding: number;
  daysUntilDue: number;
  reviewStatus: ReviewStatus;
  insightJson: string;
  sourceType: string;
  sourceId: string;
  payDate?: string | null;
  payStatus: string;
  lineItemKey: string;
  cashDate: string;
  weekNumber: number | null;
  inForecast: boolean;
  currency?: string | null;
  fxRateToAud?: number | null;
  outstandingAud?: number | null;
  fxStatus?: string | null;
  country?: string | null;
}

export interface ForecastLineDto {
  id: string;
  periodEnd: string;
  horizonDays: number;
  weekNumber: number;
  category: ForecastCategory;
  scenario: ForecastScenario;
  flow: ForecastFlow;
  baseAmount: number;
  effectiveAmount: number;
  hasAdjustment: boolean;
  partyName: string;
  invoiceNumber: string;
  label: string;
  explanation: string;
  sourceType?: string;
  sourceId?: string;
  isPrediction?: boolean;
}

export interface ForecastSheetCellDto {
  week: number;
  baseAmount: number;
  effectiveAmount: number;
  lineId: string;
  hasAdjustment: boolean;
  isPrediction?: boolean;
}

export interface ForecastSheetRowDto {
  rowKey: string;
  flow: ForecastFlow;
  partyName: string;
  invoiceNumber: string;
  sourceType?: string;
  sourceId?: string;
  cells: ForecastSheetCellDto[];
  total: number;
  /** Open transaction amount — shown before W1; weeks stay empty until assigned. */
  historicalAmount?: number;
  historicalLineId?: string;
}

export interface ForecastWeeklyTotalDto {
  week: number;
  periodEnd: string;
  inflows: number;
  outflows: number;
  net: number;
  closingCash: number;
}

export interface ForecastContributorDto {
  week: number;
  flow: ForecastFlow;
  partyName: string;
  invoiceNumber: string;
  amount: number;
  lineId: string;
}

export interface ForecastSheetDto {
  runId: string;
  asOfDate: string;
  openingCash: number;
  scenario: ForecastScenario;
  weeks: { week: number; periodEnd: string }[];
  rows: ForecastSheetRowDto[];
  weeklyTotals: ForecastWeeklyTotalDto[];
  weekContributors: ForecastContributorDto[];
}

export type CashflowRowKind =
  | "Opening"
  | "Inflow"
  | "InflowTotal"
  | "Outflow"
  | "OutflowTotal"
  | "Net"
  | "Closing"
  | "Headroom"
  | "Basis";

export type CashflowLayer = "base" | "recurring" | "adjustments" | "adjusted" | "rolling";

export type CashflowFormulaRole =
  | "base"
  | "manual"
  | "actuals"
  | "row"
  | "setup"
  | "combined"
  | string;

export interface CashflowFormulaInputDto {
  label: string;
  amount: number;
  role: CashflowFormulaRole;
}

export interface CashflowCellFormulaDto {
  formula: string;
  inputs: CashflowFormulaInputDto[];
}

export interface CashflowRowDto {
  categoryKey: string;
  label: string;
  kind: CashflowRowKind;
  isPlaceholder: boolean;
  isEditable: boolean;
  weekAmounts: number[];
  total: number;
  /** Per-week Excel-style formula + source figures (length 13). */
  weekFormulas?: CashflowCellFormulaDto[] | null;
}

export interface CashflowContributorDto {
  categoryKey: string;
  week: number;
  flow: ForecastFlow;
  partyName: string;
  invoiceNumber: string;
  amount: number;
  lineId: string;
  hasAdjustment: boolean;
  invoiceDate?: string | null;
  dueDate?: string | null;
  reviewSide?: "ar" | "ap" | string | null;
  partyExternalId?: string | null;
  currency?: string | null;
  fxRateToAud?: number | null;
  daysUntilDue?: number | null;
  daysOutstanding?: number | null;
}

export interface CashflowSheetDto {
  runId: string;
  asOfDate: string;
  week1Commencing: string;
  openingCash: number;
  minimumCashBuffer: number;
  scenario: ForecastScenario;
  layer: string;
  truthModel: string;
  weeks: { week: number; periodEnd: string }[];
  weekClosed: boolean[];
  rows: CashflowRowDto[];
  contributors: CashflowContributorDto[];
}

export interface PlannedCashCategoryDto {
  categoryKey: string;
  label: string;
  flow: ForecastFlow;
  hint: string;
}

export interface PlannedCashAmountDto {
  categoryKey: string;
  week: number;
  amount: number;
}

export interface PlannedCashSheetDto {
  categories: PlannedCashCategoryDto[];
  amounts: PlannedCashAmountDto[];
}

/** v2.2_AP_FX Setup!A21:A35 forecast line keys (excludes bank-only Ignore). */
export const CASHFLOW_LINE_KEYS = [
  "customer_receipts",
  "other_receipts",
  "vendor_payments",
  "sundry_payments",
  "amex_visa",
  "payroll",
  "payg",
  "super",
  "rent",
  "gst_bas",
  "payroll_tax",
  "interest",
  "loan",
  "other_payments",
] as const;

export const CASHFLOW_LINE_LABELS: Record<(typeof CASHFLOW_LINE_KEYS)[number], string> = {
  customer_receipts: "Customer receipts",
  other_receipts: "Other receipts",
  vendor_payments: "Vendor Payments",
  sundry_payments: "Sundry Payments",
  amex_visa: "AMEX/ANZ VISA",
  payroll: "Payroll",
  payg: "PAYG",
  super: "Super",
  rent: "Rent",
  gst_bas: "GST/BAS",
  payroll_tax: "Payroll Tax",
  interest: "Interest",
  loan: "Loan",
  other_payments: "Other Payments",
};

/** Block B / Recurring typed grid — all Setup payment & receipt rows. */
export const PLANNED_CASH_KEYS = new Set<string>([
  ...CASHFLOW_LINE_KEYS,
  // legacy keys still accepted by API (migrated server-side)
  "suppliers",
  "tax_bas",
  "other_operating_income",
  "financing_inflows",
  "other_inflows",
  "utilities",
  "tax",
  "debt",
  "insurance",
  "capex",
  "other_outflows",
]);

export const RECURRING_EDITABLE_KEYS = new Set<string>(CASHFLOW_LINE_KEYS);

export interface ForecastLatestDto {
  runId: string;
  createdAt: string;
  asOfDate: string;
  openingCash: number;
  scenarioFilter?: ForecastScenario;
  lines: ForecastLineDto[];
  sheet?: ForecastSheetDto;
}

export interface ForecastAdjustment {
  id: string;
  forecastLineId: string;
  forecastRunId: string;
  originalAmount: number;
  newAmount: number;
  reason: string;
  adjustedBy: string;
  adjustedAt: string;
  scenario: ForecastScenario;
}

export interface ScenarioWeekCloseDto {
  week: number;
  closingCash: number;
}

export interface ScenarioComparisonDto {
  scenario: ForecastScenario;
  band: string;
  openingCash: number;
  closingCashWeek13: number;
  totalInflows: number;
  totalOutflows: number;
  lowestWeeklyClosing: number;
  highestWeeklyClosing: number;
  weeklyClosingCash: ScenarioWeekCloseDto[];
}

export interface ExecutiveDashboardDto {
  generatedAt: string;
  forecastRunId?: string;
  scenario: ForecastScenario;
  openingCash: number;
  closingCashWeek13: number;
  totalInflows: number;
  totalOutflows: number;
  kpis: { key: string; label: string; value: number; unit: string; lineageLineId?: string }[];
  weeklyTotals: ForecastWeeklyTotalDto[];
  topMovers: {
    partyName: string;
    invoiceNumber: string;
    flow: ForecastFlow;
    week: number;
    amount: number;
    lineageLineId?: string;
  }[];
  drivers: {
    label: string;
    detail: string;
    amount: number;
    direction: string;
    week: number;
    lineageLineId?: string;
  }[];
  weekContributors: ForecastContributorDto[];
  scenarioComparisons: ScenarioComparisonDto[];
}

export interface LineagePathDto {
  rootEntityType: string;
  rootEntityId: string;
  nodes: {
    entityType: string;
    entityId: string;
    label: string;
    detail?: string;
    amount?: number;
    parentEntityType?: string;
    parentEntityId?: string;
  }[];
}

export interface AuditEvent {
  id: string;
  timestamp: string;
  actor: string;
  action: string;
  entityType: string;
  entityId?: string;
  detailsJson: string;
}

export interface PipelineStatus {
  stage: string;
  stages: string[];
  lastImportAt?: string;
  pendingReviews: number;
  lastForecastAt?: string;
}

export const api = {
  authRegister: (body: {
    email: string;
    password: string;
    phoneNumber: string;
    displayName?: string;
    subscriptionPlan?: string;
    paymentMethod: {
      cardNumber: string;
      expMonth: string;
      expYear: string;
      cvc: string;
      billingName: string;
    };
  }) =>
    request<AuthTokenResponse>("/api/auth/register", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  authLogin: (body: { email: string; password: string }) =>
    request<AuthTokenResponse>("/api/auth/login", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  authForgotPassword: (body: { email: string }) =>
    request<{ message: string; resetToken?: string | null }>("/api/auth/forgot-password", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  authResetPassword: (body: { email: string; token: string; newPassword: string }) =>
    request<{ message: string }>("/api/auth/reset-password", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  authMe: () => request<AuthMeResponse>("/api/auth/me"),
  health: () => request<{ status: string }>("/api/health"),
  pipeline: () => request<PipelineStatus>("/api/pipeline/status"),
  runImport: () => request<ImportBatch>("/api/imports/run", { method: "POST" }),
  listImports: () => request<ImportBatch[]>("/api/imports"),
  latestImport: () => request<ImportBatch>("/api/imports/latest"),
  listAr: () => request<ArOpenItem[]>("/api/ar/items"),
  listAp: () => request<ApOpenItem[]>("/api/ap/items"),
  runForecast: () =>
    request<{ id: string; openingCash: number; lineCount: number }>("/api/forecasts/run", {
      method: "POST",
    }),
  latestForecast: (scenario?: ForecastScenario) =>
    request<ForecastLatestDto>(
      `/api/forecasts/latest${scenario ? `?scenario=${scenario}` : ""}`,
    ),
  latestSheet: (scenario: ForecastScenario = "Expected") =>
    request<ForecastSheetDto>(`/api/forecasts/latest/sheet?scenario=${scenario}`),
  latestCashflow: (scenario: ForecastScenario = "Expected", layer: CashflowLayer = "rolling") =>
    request<CashflowSheetDto>(
      `/api/forecasts/latest/cashflow?scenario=${scenario}&layer=${layer}`,
    ),
  getPlannedCash: () => request<PlannedCashSheetDto>("/api/forecasts/planned-cash"),
  setPlannedCash: (body: {
    categoryKey: string;
    amount: number;
    week?: number;
    repeatWeekly?: boolean;
  }) =>
    request<PlannedCashSheetDto>("/api/forecasts/planned-cash", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  /** Fresh schedule workbook (fallback). Prefer pushSpreadsheet. */
  scheduleExcelUrl: (scenario: ForecastScenario = "Expected") =>
    `${API_URL}/api/forecasts/latest/schedule.xlsx?scenario=${scenario}`,
  /** Push the schedule into the user's CSV or Excel file. The server uses the active data source. */
  pushSpreadsheet: async (
    file: File,
    scenario: ForecastScenario = "Expected",
    side: "ar" | "ap" | "both" = "both",
  ) => {
    const form = new FormData();
    form.append("file", file);
    const res = await fetch(
      `${API_URL}/api/forecasts/latest/schedule/push-excel?scenario=${scenario}&side=${side}`,
      {
        method: "POST",
        headers: { ...authHeaders() },
        body: form,
        cache: "no-store",
      },
    );
    if (!res.ok) {
      const text = await res.text();
      let message = text || res.statusText;
      try {
        const parsed = JSON.parse(text) as { message?: string };
        if (parsed.message) message = parsed.message;
      } catch {
        /* keep text */
      }
      throw new ApiError(res.status, message);
    }
    const blob = await res.blob();
    const rowsUpdated = Number(res.headers.get("X-Rows-Updated") ?? "0");
    const disposition = res.headers.get("Content-Disposition") ?? "";
    const match = /filename="?([^";]+)"?/i.exec(disposition);
    const fileName = match?.[1] ?? file.name;
    return { blob, fileName, rowsUpdated };
  },
  createAdjustment: (
    forecastLineId: string,
    newAmount: number,
    reason: string,
    newWeek?: number,
  ) =>
    request<ForecastAdjustment>("/api/forecasts/adjustments", {
      method: "POST",
      body: JSON.stringify({
        forecastLineId,
        newAmount,
        reason,
        ...(newWeek != null ? { newWeek } : {}),
      }),
    }),
  listAdjustments: () => request<ForecastAdjustment[]>("/api/forecasts/adjustments"),
  dashboard: (scenario: ForecastScenario = "Expected") =>
    request<ExecutiveDashboardDto>(`/api/dashboard/executive?scenario=${scenario}`),
  lineage: (entityType: string, id: string) =>
    request<LineagePathDto>(`/api/lineage/${entityType}/${id}`),
  audit: (take = 100) => request<AuditEvent[]>(`/api/audit?take=${take}`),
  getBcSettings: () => request<BusinessCentralSettingsDto>("/api/data-sources/bc-settings"),
  saveBcSettings: (body: BusinessCentralSettingsUpdate) =>
    request<BusinessCentralSettingsDto>("/api/data-sources/bc-settings", {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  testBc: () =>
    request<{ ok: boolean; message: string }>("/api/data-sources/bc/test", { method: "POST" }),
  importBc: () => request<ImportBatch>("/api/data-sources/bc/import", { method: "POST" }),
  bcFieldMap: () => request<BcFieldMapResponse>("/api/data-sources/bc/field-map"),
  excelTemplateUrl: (kind: "ar" | "ap") =>
    `${API_URL}/api/data-sources/excel/templates/${kind}`,
  previewExcel: (kind: "ar" | "ap", file: File, options?: ExcelImportClientOptions) =>
    uploadForm<ExcelPreviewResult>(`/api/data-sources/excel/${kind}/preview`, file, excelFormExtras(options)),
  commitExcel: (kind: "ar" | "ap", file: File, options?: ExcelImportClientOptions) =>
    uploadForm<ImportBatch>(`/api/data-sources/excel/${kind}`, file, excelFormExtras(options)),
  previewPaymentCsv: (
    file: File,
    side: "ar" | "ap" | "both" = "both",
    mappings?: Record<string, string> | null,
  ) =>
    uploadForm<PaymentCsvPreviewResult>(
      `/api/data-sources/csv/payments/preview?side=${side}`,
      file,
      mappings && Object.keys(mappings).length
        ? { mappings: JSON.stringify(mappings) }
        : undefined,
    ),
  commitPaymentCsv: (
    file: File,
    take = 400,
    side: "ar" | "ap" | "both" = "both",
    replace: "side" | "all" | "none" = "side",
    mappings?: Record<string, string> | null,
  ) =>
    uploadForm<ImportBatch>(
      `/api/data-sources/csv/payments?take=${take}&side=${side}&replace=${replace}`,
      file,
      mappings && Object.keys(mappings).length
        ? { mappings: JSON.stringify(mappings) }
        : undefined,
    ),
  dataSourceStatus: () => request<DataSourceStatusDto>("/api/data-sources/status"),
  disconnectCsv: () =>
    request<DataSourceStatusDto>("/api/data-sources/csv/payments/disconnect", { method: "POST" }),
  disconnectBc: () =>
    request<DataSourceStatusDto>("/api/data-sources/bc/disconnect", { method: "POST" }),

  getSetup: () => request<ForecastSetupDto>("/api/setup"),
  updateSetup: (body: Partial<UpdateForecastSetupRequest>) =>
    request<ForecastSetupDto>("/api/setup", { method: "PUT", body: JSON.stringify(body) }),
  getRecurring: () => request<RecurringSheetDto>("/api/recurring"),
  setRecurring: (body: {
    lineItemKey: string;
    amount: number;
    week?: number;
    repeatWeekly?: boolean;
  }) =>
    request<RecurringSheetDto>("/api/recurring", { method: "POST", body: JSON.stringify(body) }),
  listManualAdjustments: () => request<ManualAdjustmentDto[]>("/api/manual-adjustments"),
  createManualAdjustment: (body: {
    weekNumber: number;
    lineItemKey: string;
    amount: number;
    reason: string;
    loggedDate?: string;
  }) =>
    request<ManualAdjustmentDto>("/api/manual-adjustments", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  listNamedManualLines: () =>
    request<NamedManualLineDto[]>("/api/manual-adjustments/named-lines"),
  createNamedManualLine: (body: {
    lineItemKey: string;
    name: string;
    weekNumber?: number;
    amount?: number;
  }) =>
    request<NamedManualLineDto>("/api/manual-adjustments/named-lines", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  upsertNamedManualCell: (body: {
    lineItemKey: string;
    name: string;
    weekNumber: number;
    amount: number;
  }) =>
    request<NamedManualLineDto>("/api/manual-adjustments/named-lines/cell", {
      method: "PUT",
      body: JSON.stringify(body),
    }),
  removeNamedManualLine: (lineItemKey: string, name: string) =>
    request<void>(
      `/api/manual-adjustments/named-lines?lineItemKey=${encodeURIComponent(lineItemKey)}&name=${encodeURIComponent(name)}`,
      { method: "DELETE" },
    ),
  setManualAdjustmentStatus: (id: string, status: "Active" | "Reversed") =>
    request<ManualAdjustmentDto>(`/api/manual-adjustments/${id}/status`, {
      method: "POST",
      body: JSON.stringify({ status }),
    }),
  listArOverrides: () => request<ArOverrideDto[]>("/api/overrides/ar"),
  upsertArOverride: (body: UpsertArOverrideRequest) =>
    request<OverrideSaveResult<ArOverrideDto>>("/api/overrides/ar", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  listApOverrides: () => request<ApOverrideDto[]>("/api/overrides/ap"),
  upsertApOverride: (body: UpsertApOverrideRequest) =>
    request<OverrideSaveResult<ApOverrideDto>>("/api/overrides/ap", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  getColumnConfig: (side: "ar" | "ap" | "bank") =>
    request<ColumnConfigSheetDto>(`/api/column-config/${side}`),
  saveColumnConfig: (side: "ar" | "ap" | "bank", columns: ColumnConfigColumnDto[]) =>
    request<ColumnConfigSheetDto>(`/api/column-config/${side}`, {
      method: "PUT",
      body: JSON.stringify({ columns }),
    }),
  overrideSummaries: () => request<ArApSummaryDto>("/api/overrides/summaries"),
  listBank: () => request<BankTransactionDto[]>("/api/bank"),
  importBank: (lines: ImportBankLineRequest[]) =>
    request<BankTransactionDto[]>("/api/bank/import", {
      method: "POST",
      body: JSON.stringify(lines),
    }),
  importBankExtract: (lines: ImportBankExtractLineRequest[]) =>
    request<BankTransactionDto[]>("/api/bank/import-extract", {
      method: "POST",
      body: JSON.stringify(lines),
    }),
  getBankReconciliation: () => request<BankReconciliationDto>("/api/bank/reconciliation"),
  setBankOverride: (id: string, categoryOverride: string | null) =>
    request<BankTransactionDto>(`/api/bank/${id}/override`, {
      method: "POST",
      body: JSON.stringify({ categoryOverride }),
    }),
  clearBank: () => request<void>("/api/bank", { method: "DELETE" }),
  listBankRules: () => request<BankRuleDto[]>("/api/bank/rules"),
  upsertBankRule: (body: {
    keyword: string;
    lineItemKey: string;
    note?: string;
    sortOrder?: number;
    id?: string;
  }) => request<BankRuleDto>("/api/bank/rules", { method: "POST", body: JSON.stringify(body) }),
  deleteBankRule: (id: string) => request<void>(`/api/bank/rules/${id}`, { method: "DELETE" }),
  listFxRates: () => request<FxRateDto[]>("/api/fx/rates"),
  upsertFxRate: (body: { currency: string; rateToAud: number; sourceNote?: string; id?: string }) =>
    request<FxRateDto>("/api/fx/rates", { method: "POST", body: JSON.stringify(body) }),
  listSupplierCurrencies: () => request<SupplierCurrencyRuleDto[]>("/api/fx/supplier-currencies"),
  upsertSupplierCurrency: (body: {
    supplierName: string;
    currency: string;
    note?: string;
    id?: string;
  }) =>
    request<SupplierCurrencyRuleDto>("/api/fx/supplier-currencies", {
      method: "POST",
      body: JSON.stringify(body),
    }),
  deleteSupplierCurrency: (id: string) =>
    request<void>(`/api/fx/supplier-currencies/${id}`, { method: "DELETE" }),
  refreshApFx: () => request<{ status: string }>("/api/fx/refresh-ap", { method: "POST" }),
  refreshArFx: () => request<{ status: string }>("/api/fx/refresh-ar", { method: "POST" }),
  refreshAllFx: () => request<{ status: string }>("/api/fx/refresh-all", { method: "POST" }),
  getActuals: () => request<ActualsSheetDto>("/api/actuals"),
  getSnapshots: () => request<SnapshotsSheetDto>("/api/snapshots"),
  lockSnapshot: (weekNumber: number) =>
    request<SnapshotsSheetDto>(`/api/snapshots/${weekNumber}/lock`, { method: "POST" }),
  unlockSnapshot: (weekNumber: number) =>
    request<SnapshotsSheetDto>(`/api/snapshots/${weekNumber}/unlock`, { method: "POST" }),
  getVariance: () => request<VarianceSheetDto>("/api/variance"),
  getApPivot: () => request<ApPivotDto>("/api/pivot/ap"),
  getArPivot: () => request<ArPivotDto>("/api/pivot/ar"),
};

export interface ForecastSetupDto {
  businessName: string;
  currency: string;
  week1Commencing: string;
  week1IsMonday: boolean;
  openingCash: number;
  minimumCashBuffer: number;
  lastClosedWeek: number;
  arLagDays: number;
  apLagDays: number;
  lineItemLabels: Record<string, string>;
  lineItems: {
    key: string;
    defaultLabel: string;
    flow: ForecastFlow;
    type: string;
    bankOnly: boolean;
    isCustom?: boolean;
    hidden?: boolean;
  }[];
  customLineItems?: { key: string; label: string; flow: ForecastFlow }[];
  hiddenLineItemKeys?: string[];
  weekCommencingDates: string[];
  statementClosingBalance?: number | null;
  health: {
    week1MondayCheck: string;
    activeManualAdjustments: number;
    activeAdjustmentsOutsideWindow: number;
    lowestRollingClosingCash?: number | null;
    weeksBelowBuffer?: number | null;
    lockedSnapshotWeeks: number;
    arReconcileCheck?: string | null;
    apReconcileCheck?: string | null;
    bankDefaultedCount: number;
    bankOutsideWindowCount: number;
    bankPossibleDuplicateCount: number;
    bankBalanceDifference?: number | null;
    bankNoAudAmountCount?: number | null;
  };
}

export interface UpdateForecastSetupRequest {
  businessName?: string;
  currency?: string;
  week1Commencing?: string;
  openingCash?: number;
  minimumCashBuffer?: number;
  lastClosedWeek?: number;
  arLagDays?: number;
  apLagDays?: number;
  lineItemLabels?: Record<string, string>;
  statementClosingBalance?: number | null;
  customLineItems?: { key: string; label: string; flow: ForecastFlow }[];
  hiddenLineItemKeys?: string[];
}

export interface RecurringSheetDto {
  lineItems: { key: string; defaultLabel: string; flow: ForecastFlow; type: string; bankOnly: boolean }[];
  amounts: { lineItemKey: string; week: number; amount: number }[];
  weekCommencingDates: string[];
}

export interface ManualAdjustmentDto {
  id: string;
  loggedDate: string;
  weekNumber: number;
  lineItemKey: string;
  label: string;
  amount: number;
  reason: string;
  status: string;
  loggedBy: string;
  createdAt: string;
  windowCheck: string;
}

export interface NamedManualLineDto {
  lineItemKey: string;
  name: string;
  weekAmounts: number[];
  total: number;
}

export interface ArOverrideDto {
  invoiceNumber: string;
  expectedReceiptDate?: string | null;
  includeStatus: string;
  lineItemKey: string;
  note?: string | null;
}

export interface OverrideSaveResult<T> {
  overrideRow: T;
  forecastRunId: string;
  lineCount: number;
}

export interface ColumnConfigColumnDto {
  id: string;
  targetField: string;
  displayName: string;
  sourceHeader?: string | null;
  enabled: boolean;
  sortOrder: number;
}

export interface ColumnConfigSheetDto {
  side: string;
  columns: ColumnConfigColumnDto[];
}

export interface ApOverrideDto {
  invoiceNumber: string;
  payDate?: string | null;
  payStatus: string;
  lineItemKey: string;
  note?: string | null;
}

export interface UpsertArOverrideRequest {
  invoiceNumber: string;
  expectedReceiptDate?: string | null;
  includeStatus?: string;
  lineItemKey?: string;
  note?: string;
}

export interface UpsertApOverrideRequest {
  invoiceNumber: string;
  payDate?: string | null;
  payStatus?: string;
  lineItemKey?: string;
  note?: string;
}

export interface ArApSummaryDto {
  arExpectedByWeek: number[];
  arBeyond: number;
  arExcluded: number;
  arOutstanding: number;
  arReconcileDiff: number;
  apByLineItemWeek: Record<string, number[]>;
  apBeyond: number;
  apOnHold: number;
  apOutstanding: number;
  apReconcileDiff: number;
}

export interface ImportBankLineRequest {
  date: string;
  description: string;
  amount: number;
  reference?: string;
  categoryOverride?: string;
}

/** Bank Extract paste (workbook A:X) — Deposit/Payment or CR/DR × FX → AUD. */
export interface ImportBankExtractLineRequest {
  transactionDate: string;
  narrative: string;
  absoluteAmount: number;
  transactionIndicator: string;
  account?: string;
  currency?: string;
  bankReference?: string;
  categoryOverride?: string;
  fxRateOverride?: number | null;
}

export interface BankTransactionDto {
  id: string;
  date: string;
  description: string;
  amount: number;
  reference?: string | null;
  categoryOverride?: string | null;
  finalCategoryKey: string;
  finalCategoryLabel: string;
  weekNumber?: number | null;
  flags: string;
  matchedByRule: boolean;
  account?: string | null;
  currency?: string | null;
  originalAmount?: number | null;
  fxRateToAud?: number | null;
  source?: string | null;
  extractRow?: number | null;
  ruleRow?: number | null;
}

export interface BankReconciliationDto {
  openingCash: number;
  netBankWeeks1To13: number;
  calculatedClosing: number;
  statementClosingBalance?: number | null;
  difference?: number | null;
  defaultedCount: number;
  outsideWindowCount: number;
  possibleDuplicateCount: number;
  noAudAmountCount: number;
}

export interface FxRateDto {
  id: string;
  currency: string;
  rateToAud: number;
  updatedAt?: string | null;
  sourceNote?: string | null;
}

export interface SupplierCurrencyRuleDto {
  id: string;
  supplierName: string;
  currency: string;
  note?: string | null;
}

export interface BankRuleDto {
  id: string;
  keyword: string;
  lineItemKey: string;
  label: string;
  note?: string | null;
  sortOrder: number;
}

export interface ActualsSheetDto {
  week1Commencing: string;
  lastClosedWeek: number;
  weekCommencingDates: string[];
  weekClosed: boolean[];
  rows: { categoryKey: string; label: string; kind: string; weekAmounts: (number | null)[]; total: number }[];
  netBankActivityOpenWeeks: (number | null)[];
  bankLineCountsOpenWeeks: (number | null)[];
}

export interface SnapshotsSheetDto {
  weekCommencingDates: string[];
  statuses: string[];
  weeks: { weekNumber: number; locked: boolean; amounts?: Record<string, number> | null }[];
}

export interface VarianceSheetDto {
  weekCommencingDates: string[];
  weekClosed: boolean[];
  forecastBasis: string[];
  rows: { categoryKey: string; label: string; kind: string; weekAmounts: (number | null)[]; total: number }[];
  forecastClosing: (number | null)[];
  actualClosing: (number | null)[];
  closingVariance: (number | null)[];
  netVariancePctOfForecast?: (number | null)[];
  forecastNetCashFlow?: (number | null)[];
  actualNetCashFlow?: (number | null)[];
}

export interface ApPivotDto {
  week1Commencing: string;
  weekCommencingDates: string[];
  rows: { vendorName: string; weeks: number[]; beyond: number; total: number }[];
}

export interface ArPivotDto {
  week1Commencing: string;
  weekCommencingDates: string[];
  rows: { customerName: string; weeks: number[]; beyond: number; total: number }[];
}

export interface BusinessCentralSettingsDto {
  tenantId: string;
  environment: string;
  companyId: string;
  clientId: string;
  hasClientSecret: boolean;
}

export interface BusinessCentralSettingsUpdate {
  tenantId: string;
  environment: string;
  companyId: string;
  clientId: string;
  clientSecret?: string;
}

export interface FieldMappingDto {
  targetField: string;
  cashflowRole: string;
  sourceColumn?: string | null;
  sample?: string | null;
  required: boolean;
  mapped: boolean;
}

export interface ExcelSheetInfo {
  name: string;
  index: number;
  usedRows: number;
  usedCols: number;
}

export interface ExcelImportClientOptions {
  sheetName?: string | null;
  headerRow?: number;
  /** targetField → raw source header */
  mappings?: Record<string, string> | null;
}

export interface ExcelPreviewResult {
  rowCount: number;
  headers: string[];
  sampleRows: Record<string, string>[];
  errors: string[];
  mappings: FieldMappingDto[];
  sheets: ExcelSheetInfo[];
  selectedSheet: string;
  headerRow: number;
  gridRows: string[][];
}

export interface PaymentCsvPreviewResult {
  rowCount: number;
  arCandidateCount: number;
  apCandidateCount: number;
  headers: string[];
  sampleRows: Record<string, string>[];
  classificationNotes: string[];
  errors: string[];
  mappings: FieldMappingDto[];
}

export interface BcFieldMapResponse {
  description: string;
  salesInvoiceMappings: FieldMappingDto[];
  purchaseInvoiceMappings: FieldMappingDto[];
}

export interface DataSourceStatusDto {
  activeSource: string;
  csvConnected: boolean;
  csvFileName?: string | null;
  csvArFileName?: string | null;
  csvApFileName?: string | null;
  csvConnectedAt?: string | null;
  csvArCount: number;
  csvApCount: number;
  bcConfigured: boolean;
  bcConnected: boolean;
  bcTenantId?: string | null;
  bcCompanyId?: string | null;
  latestBatch?: ImportBatch | null;
  excelFileName?: string | null;
  bankTransactionCount?: number;
}

function excelFormExtras(options?: ExcelImportClientOptions): Record<string, string> {
  const extras: Record<string, string> = {};
  if (!options) return extras;
  if (options.sheetName) extras.sheetName = options.sheetName;
  if (options.headerRow != null && options.headerRow > 0)
    extras.headerRow = String(options.headerRow);
  if (options.mappings && Object.keys(options.mappings).length > 0)
    extras.mappings = JSON.stringify(options.mappings);
  return extras;
}

export function mappingsToColumnMap(mappings: FieldMappingDto[]): Record<string, string> {
  const map: Record<string, string> = {};
  for (const m of mappings) {
    if (m.sourceColumn) map[m.targetField] = m.sourceColumn;
  }
  return map;
}

async function uploadForm<T>(
  path: string,
  file: File,
  extras?: Record<string, string>,
): Promise<T> {
  const form = new FormData();
  form.append("file", file);
  if (extras) {
    for (const [k, v] of Object.entries(extras)) form.append(k, v);
  }
  const res = await fetch(`${API_URL}${path}`, {
    method: "POST",
    headers: { ...authHeaders() },
    body: form,
    cache: "no-store",
  });
  if (!res.ok) {
    const text = await res.text();
    throw new ApiError(res.status, text || res.statusText);
  }
  return res.json() as Promise<T>;
}

export const apiBaseUrl = API_URL;
