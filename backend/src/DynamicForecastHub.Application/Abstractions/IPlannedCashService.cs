using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Abstractions;

/// <summary>Backward-compatible facade over Recurring (Block B planned-cash helper).</summary>
public interface IPlannedCashService
{
    Task<PlannedCashSheetDto> GetAsync(CancellationToken cancellationToken = default);
    Task<PlannedCashSheetDto> SetAsync(SetPlannedCashRequest request, string actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlannedCashAmountDto>> ListAmountsAsync(CancellationToken cancellationToken = default);
}

public sealed record SetPlannedCashRequest(
    string CategoryKey,
    decimal Amount,
    int? Week = null,
    bool RepeatWeekly = false);

public sealed record PlannedCashSheetDto(
    IReadOnlyList<PlannedCashCategoryDto> Categories,
    IReadOnlyList<PlannedCashAmountDto> Amounts);

public sealed record PlannedCashCategoryDto(
    string CategoryKey,
    string Label,
    ForecastFlow Flow,
    string Hint);

public sealed record PlannedCashAmountDto(
    string CategoryKey,
    int Week,
    decimal Amount);

/// <summary>Legacy alias — prefer <see cref="CashflowLineItemCatalog"/>.</summary>
public static class PlannedCashCatalog
{
    public const string InvoicePrefix = CashflowLineItemCatalog.InvoicePrefix;

    public static readonly IReadOnlyList<PlannedCashCategoryDto> Categories =
        CashflowLineItemCatalog.Items
            .Where(i => !i.BankOnly)
            .Select(i => new PlannedCashCategoryDto(i.Key, i.DefaultLabel, i.Flow, i.DefaultLabel))
            .ToList();

    public static PlannedCashCategoryDto? Find(string categoryKey)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(categoryKey);
        var item = CashflowLineItemCatalog.Find(key);
        return item is null || item.BankOnly
            ? null
            : new PlannedCashCategoryDto(item.Key, item.DefaultLabel, item.Flow, item.DefaultLabel);
    }

    public static string InvoiceNumber(string categoryKey) =>
        CashflowLineItemCatalog.InvoiceNumber(CashflowLineItemCatalog.MigrateLegacyKey(categoryKey));

    public static string? CategoryKeyFromInvoice(string invoiceNumber) =>
        CashflowLineItemCatalog.KeyFromInvoice(invoiceNumber);
}
