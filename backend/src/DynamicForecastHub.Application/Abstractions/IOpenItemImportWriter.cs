using DynamicForecastHub.Domain.Entities;

namespace DynamicForecastHub.Application.Abstractions;

public interface IOpenItemImportWriter
{
    Task<ImportBatch> BeginBatchAsync(string source, CancellationToken cancellationToken = default);

    Task CompleteBatchAsync(
        ImportBatch batch,
        string actor,
        string message,
        CancellationToken cancellationToken = default);

    Task FailBatchAsync(ImportBatch batch, string message, CancellationToken cancellationToken = default);

    Task<int> UpsertCustomersAsync(IEnumerable<BcCustomer> items, Guid batchId, CancellationToken cancellationToken = default);
    Task<int> UpsertVendorsAsync(IEnumerable<BcVendor> items, Guid batchId, CancellationToken cancellationToken = default);
    Task<int> UpsertSalesAsync(IEnumerable<BcSalesInvoice> items, Guid batchId, DateOnly asOf, CancellationToken cancellationToken = default);
    Task<int> UpsertPurchasesAsync(IEnumerable<BcPurchaseInvoice> items, Guid batchId, DateOnly asOf, CancellationToken cancellationToken = default);
    Task<int> UpsertGlAsync(IEnumerable<BcGlEntry> items, Guid batchId, CancellationToken cancellationToken = default);
    Task SetOpeningCashAsync(decimal amount, CancellationToken cancellationToken = default);

    /// <summary>Removes prior AR/AP invoices, parties, GL, validations, and forecasts before a new dataset loads.</summary>
    Task ClearOperationalDatasetAsync(CancellationToken cancellationToken = default);

    /// <summary>Removes only receivables (sales invoices + AR open items).</summary>
    Task ClearArDatasetAsync(CancellationToken cancellationToken = default);

    /// <summary>Removes only payables (purchase invoices + AP open items).</summary>
    Task ClearApDatasetAsync(CancellationToken cancellationToken = default);

    Task ReplaceHistoricalWeekStatsAsync(
        IEnumerable<HistoricalWeekStat> stats, CancellationToken cancellationToken = default);
}

public interface IExcelImportService
{
    byte[] BuildArTemplate();
    byte[] BuildApTemplate();
    /// <summary>
    /// Builds a multi-sheet workbook (Receivables / Payables) from the 13-week payment schedule spreadsheet.
    /// Excludes historical-fill / prediction-only cells. DueDate = week period end.
    /// </summary>
    byte[] BuildScheduleWorkbook(ForecastSheetDto sheet);

    /// <summary>
    /// Patches DueDate / Amount / RemainingAmount on the caller's existing workbook using the schedule.
    /// When <paramref name="cashflow"/> is provided, also writes/refreshes an Actuals-style Cashflow sheet.
    /// Preserves sheets, extra columns, and unmatched rows. Returns (bytes, rowsUpdated).
    /// </summary>
    (byte[] Content, int RowsUpdated) UpdateExistingWorkbook(
        Stream workbook,
        ForecastSheetDto sheet,
        CashflowSheetDto? cashflow = null);
    ExcelPreviewResult PreviewAr(Stream stream, ExcelImportOptions? options = null);
    ExcelPreviewResult PreviewAp(Stream stream, ExcelImportOptions? options = null);
    Task<ImportBatch> CommitArAsync(
        Stream stream,
        string actor,
        ExcelImportOptions? options = null,
        CancellationToken cancellationToken = default);
    Task<ImportBatch> CommitApAsync(
        Stream stream,
        string actor,
        ExcelImportOptions? options = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Sheet / header / column-map options shared by Excel preview and commit.</summary>
public sealed record ExcelImportOptions(
    string? SheetName = null,
    int HeaderRow = 1,
    IReadOnlyDictionary<string, string>? ColumnMap = null);

public sealed record ExcelSheetInfo(string Name, int Index, int UsedRows, int UsedCols);

/// <summary>Which cash side a payment-history CSV maps into.</summary>
public enum PaymentCsvSide
{
    /// <summary>Classify rows by payment method into AR and AP (combined Dataset.csv).</summary>
    Both,
    /// <summary>Force all rows into receivables.</summary>
    Ar,
    /// <summary>Force all rows into payables.</summary>
    Ap
}

/// <summary>How much of the operational dataset to clear before a CSV commit.</summary>
public enum PaymentCsvReplaceScope
{
    /// <summary>Clear only the side being imported (keeps the other side).</summary>
    Side,
    /// <summary>Wipe AR + AP + hist before import.</summary>
    All,
    /// <summary>Append without clearing (second file in a paired AR+AP import).</summary>
    None
}

public interface IPaymentHistoryCsvImportService
{
    /// <param name="columnMap">Optional targetField → raw CSV header overrides (same shape as Excel).</param>
    PaymentCsvPreviewResult Preview(
        Stream stream,
        PaymentCsvSide side = PaymentCsvSide.Both,
        IReadOnlyDictionary<string, string>? columnMap = null);
    Task<ImportBatch> CommitAsync(
        Stream stream,
        string actor,
        string? fileName = null,
        int take = 400,
        PaymentCsvSide side = PaymentCsvSide.Both,
        PaymentCsvReplaceScope replace = PaymentCsvReplaceScope.Side,
        IReadOnlyDictionary<string, string>? columnMap = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Patches due date and amount columns on the caller's existing payment CSV using the schedule.
    /// When <paramref name="side"/> is Ar or Ap, only matching schedule rows on that side are applied.
    /// Preserves other columns and unmatched rows. Returns (bytes, rowsUpdated).
    /// </summary>
    (byte[] Content, int RowsUpdated) UpdateExistingCsv(
        Stream csv,
        ForecastSheetDto sheet,
        PaymentCsvSide side = PaymentCsvSide.Both);
}

/// <summary>
/// One source→cashflow field link (ADF-style mapping preview).
/// </summary>
public sealed record FieldMappingDto(
    string TargetField,
    string CashflowRole,
    string? SourceColumn,
    string? Sample,
    bool Required,
    bool Mapped);

public sealed record ExcelPreviewResult(
    int RowCount,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyDictionary<string, string>> SampleRows,
    IReadOnlyList<string> Errors,
    IReadOnlyList<FieldMappingDto> Mappings,
    IReadOnlyList<ExcelSheetInfo> Sheets,
    string SelectedSheet,
    int HeaderRow,
    IReadOnlyList<IReadOnlyList<string>> GridRows);

public sealed record PaymentCsvPreviewResult(
    int RowCount,
    int ArCandidateCount,
    int ApCandidateCount,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyDictionary<string, string>> SampleRows,
    IReadOnlyList<string> ClassificationNotes,
    IReadOnlyList<string> Errors,
    IReadOnlyList<FieldMappingDto> Mappings);

public sealed record BcFieldMapResponse(
    string Description,
    IReadOnlyList<FieldMappingDto> SalesInvoiceMappings,
    IReadOnlyList<FieldMappingDto> PurchaseInvoiceMappings);

public interface IDataSourceConnectionService
{
    Task<DataSourceStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);
    /// <param name="csvSide">When source is PaymentHistoryCsv, which filename slot to set (Ar / Ap / Both).</param>
    /// <param name="clearOtherCsvSide">When true with Side=Ar or Ap after a full replace, clears the other filename.</param>
    Task MarkActiveAsync(
        string source,
        string? fileName = null,
        PaymentCsvSide? csvSide = null,
        bool clearOtherCsvSide = false,
        CancellationToken cancellationToken = default);
    Task<DataSourceStatusDto> DisconnectCsvAsync(string actor, CancellationToken cancellationToken = default);
    Task<DataSourceStatusDto> DisconnectBusinessCentralAsync(string actor, CancellationToken cancellationToken = default);
}

public sealed record DataSourceStatusDto(
    string ActiveSource,
    bool CsvConnected,
    string? CsvFileName,
    string? CsvArFileName,
    string? CsvApFileName,
    DateTimeOffset? CsvConnectedAt,
    int CsvArCount,
    int CsvApCount,
    bool BcConfigured,
    bool BcConnected,
    string? BcTenantId,
    string? BcCompanyId,
    ImportBatch? LatestBatch,
    string? ExcelFileName = null,
    int BankTransactionCount = 0);

public interface IBusinessCentralSettingsStore
{
    Task<BusinessCentralSettingsDto> GetAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(BusinessCentralSettingsUpdate update, CancellationToken cancellationToken = default);
    Task ClearAsync(CancellationToken cancellationToken = default);
}

public interface IBusinessCentralImportService
{
    Task<BusinessCentralTestResult> TestConnectionAsync(CancellationToken cancellationToken = default);
    Task<ImportBatch> ImportAsync(string actor, CancellationToken cancellationToken = default);
    /// <summary>Static BC API field → cashflow mapping (shown before import).</summary>
    BcFieldMapResponse GetFieldMap();
}

public sealed record BusinessCentralSettingsDto(
    string TenantId,
    string Environment,
    string CompanyId,
    string ClientId,
    bool HasClientSecret);

public sealed record BusinessCentralSettingsUpdate(
    string TenantId,
    string Environment,
    string CompanyId,
    string ClientId,
    string? ClientSecret);

public sealed record BusinessCentralTestResult(bool Ok, string Message);
