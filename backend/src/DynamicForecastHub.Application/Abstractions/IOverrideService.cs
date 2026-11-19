namespace DynamicForecastHub.Application.Abstractions;

public interface IOverrideService
{
    Task<IReadOnlyList<ArOverrideDto>> ListArAsync(CancellationToken cancellationToken = default);
    Task<ArOverrideDto> UpsertArAsync(UpsertArOverrideRequest request, string actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApOverrideDto>> ListApAsync(CancellationToken cancellationToken = default);
    Task<ApOverrideDto> UpsertApAsync(UpsertApOverrideRequest request, string actor, CancellationToken cancellationToken = default);
    Task<ArApSummaryDto> GetSummariesAsync(CancellationToken cancellationToken = default);
}

public sealed record UpsertArOverrideRequest(
    string InvoiceNumber,
    DateOnly? ExpectedReceiptDate = null,
    string? IncludeStatus = null,
    string? LineItemKey = null,
    string? Note = null);

public sealed record UpsertApOverrideRequest(
    string InvoiceNumber,
    DateOnly? PayDate = null,
    string? PayStatus = null,
    string? LineItemKey = null,
    string? Note = null);

public sealed record ArOverrideDto(
    string InvoiceNumber,
    DateOnly? ExpectedReceiptDate,
    string IncludeStatus,
    string LineItemKey,
    string? Note);

public sealed record ApOverrideDto(
    string InvoiceNumber,
    DateOnly? PayDate,
    string PayStatus,
    string LineItemKey,
    string? Note);

public sealed record ArApSummaryDto(
    IReadOnlyList<decimal> ArExpectedByWeek,
    decimal ArBeyond,
    decimal ArExcluded,
    decimal ArOutstanding,
    decimal ArReconcileDiff,
    IReadOnlyDictionary<string, IReadOnlyList<decimal>> ApByLineItemWeek,
    decimal ApBeyond,
    decimal ApOnHold,
    decimal ApOutstanding,
    decimal ApReconcileDiff);
