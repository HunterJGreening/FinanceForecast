using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Abstractions;

public interface IOpenItemReviewService
{
    Task<IReadOnlyList<ArReviewItemDto>> ListArAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApReviewItemDto>> ListApAsync(CancellationToken cancellationToken = default);
}

public sealed record ArReviewItemDto(
    Guid Id,
    string InvoiceNumber,
    string CustomerExternalId,
    string CustomerName,
    DateOnly InvoiceDate,
    DateOnly DueDate,
    decimal Amount,
    decimal RemainingAmount,
    int DaysOutstanding,
    int DaysUntilDue,
    ReviewStatus ReviewStatus,
    string InsightJson,
    string SourceType,
    Guid SourceId,
    DateOnly? ExpectedReceiptDate,
    string IncludeStatus,
    string LineItemKey,
    DateOnly CashDate,
    int? WeekNumber,
    bool InForecast,
    string? Currency = null,
    decimal? FxRateToAud = null,
    decimal? OutstandingAud = null,
    string? FxStatus = null,
    string? Country = null);

public sealed record ApReviewItemDto(
    Guid Id,
    string InvoiceNumber,
    string VendorExternalId,
    string VendorName,
    DateOnly InvoiceDate,
    DateOnly DueDate,
    decimal Amount,
    decimal RemainingAmount,
    int DaysOutstanding,
    int DaysUntilDue,
    ReviewStatus ReviewStatus,
    string InsightJson,
    string SourceType,
    Guid SourceId,
    DateOnly? PayDate,
    string PayStatus,
    string LineItemKey,
    DateOnly CashDate,
    int? WeekNumber,
    bool InForecast,
    string? Currency = null,
    decimal? FxRateToAud = null,
    decimal? OutstandingAud = null,
    string? FxStatus = null,
    string? Country = null);
