using DynamicForecastHub.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class OpenItemReviewService(IAppDbContext db, ISetupService setupService) : IOpenItemReviewService
{
    public async Task<IReadOnlyList<ArReviewItemDto>> ListArAsync(CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var receiptKeys = new HashSet<string>(categories.ReceiptKeys, StringComparer.OrdinalIgnoreCase);
        var overrides = (await db.ArOverrides.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
        var items = await db.ArOpenItems.AsNoTracking()
            .OrderByDescending(x => x.DaysOutstanding)
            .ToListAsync(cancellationToken);

        return items.Select(item =>
        {
            overrides.TryGetValue(item.InvoiceNumber, out var ov);
            var includeStatus = ov?.IncludeStatus ?? "Include";
            var lineItemKey = CashflowLineItemCatalog.MigrateLegacyKey(
                ov?.LineItemKey ?? item.LineItemKey ?? "customer_receipts");
            if (!receiptKeys.Contains(lineItemKey))
                lineItemKey = "customer_receipts";
            var cashDate = ov?.ExpectedReceiptDate ?? item.DueDate.AddDays(setup.ArLagDays);
            if (cashDate < setup.Week1Commencing) cashDate = setup.Week1Commencing;
            var week = setup.WeekForCashDate(cashDate);
            var inForecast = includeStatus != "Exclude" && week is not null;
            return new ArReviewItemDto(
                item.Id,
                item.InvoiceNumber,
                item.CustomerExternalId,
                item.CustomerName,
                item.InvoiceDate,
                item.DueDate,
                item.Amount,
                item.RemainingAmount,
                item.DaysOutstanding,
                item.DaysUntilDue,
                item.ReviewStatus,
                item.InsightJson,
                item.SourceType,
                item.SourceId,
                ov?.ExpectedReceiptDate,
                includeStatus,
                lineItemKey,
                cashDate,
                week,
                inForecast,
                item.Currency,
                item.FxRateToAud,
                item.OutstandingAud,
                item.FxStatus,
                item.Country);
        }).ToList();
    }

    public async Task<IReadOnlyList<ApReviewItemDto>> ListApAsync(CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var paymentKeys = new HashSet<string>(categories.PaymentKeys, StringComparer.OrdinalIgnoreCase);
        var overrides = (await db.ApOverrides.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
        var items = await db.ApOpenItems.AsNoTracking()
            .OrderBy(x => x.DaysUntilDue)
            .ToListAsync(cancellationToken);

        return items.Select(item =>
        {
            overrides.TryGetValue(item.InvoiceNumber, out var ov);
            var payStatus = ov?.PayStatus ?? "Pay";
            var lineItemKey = CashflowLineItemCatalog.MigrateLegacyKey(
                ov?.LineItemKey ?? CashflowLineItemCatalog.ApDefaultKey);
            if (!paymentKeys.Contains(lineItemKey))
                lineItemKey = CashflowLineItemCatalog.ApDefaultKey;
            var cashDate = ov?.PayDate ?? item.DueDate.AddDays(setup.ApLagDays);
            if (cashDate < setup.Week1Commencing) cashDate = setup.Week1Commencing;
            var week = setup.WeekForCashDate(cashDate);
            var inForecast = payStatus != "Hold" && week is not null;
            return new ApReviewItemDto(
                item.Id,
                item.InvoiceNumber,
                item.VendorExternalId,
                item.VendorName,
                item.InvoiceDate,
                item.DueDate,
                item.Amount,
                item.RemainingAmount,
                item.DaysOutstanding,
                item.DaysUntilDue,
                item.ReviewStatus,
                item.InsightJson,
                item.SourceType,
                item.SourceId,
                ov?.PayDate,
                payStatus,
                lineItemKey,
                cashDate,
                week,
                inForecast,
                item.Currency,
                item.FxRateToAud,
                item.OutstandingAud,
                item.FxStatus,
                item.Country);
        }).ToList();
    }
}
