namespace DynamicForecastHub.Application.Abstractions;

public interface IImportHistoryService
{
    Task<IReadOnlyList<ImportHistorySummaryDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<ImportHistoryDetailDto?> GetAsync(Guid batchId, CancellationToken cancellationToken = default);
}

public sealed record ImportHistorySummaryDto(
    Guid BatchId,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? ArchivedAt,
    string Source,
    string? FileName,
    string Status,
    int SalesInvoiceCount,
    int PurchaseInvoiceCount,
    decimal? OpeningCash,
    decimal? ClosingCash,
    decimal? NetCash,
    bool HasSnapshot);

public sealed record ImportHistoryDetailDto(
    Guid BatchId,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? ArchivedAt,
    string Source,
    string? FileName,
    string Status,
    int SalesInvoiceCount,
    int PurchaseInvoiceCount,
    decimal? OpeningCash,
    decimal? ClosingCash,
    decimal? NetCash,
    bool HasSnapshot,
    string? Message,
    int ArchivedArCount,
    int ArchivedApCount,
    IReadOnlyDictionary<string, decimal> WeekTotals);
