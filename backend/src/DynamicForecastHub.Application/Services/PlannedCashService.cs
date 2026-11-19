using DynamicForecastHub.Application.Abstractions;

namespace DynamicForecastHub.Application.Services;

/// <summary>Adapter: planned-cash API → Recurring service (Excel taxonomy).</summary>
public sealed class PlannedCashService(IRecurringService recurring) : IPlannedCashService
{
    public async Task<PlannedCashSheetDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var sheet = await recurring.GetAsync(cancellationToken);
        return new PlannedCashSheetDto(
            sheet.LineItems.Select(i => new PlannedCashCategoryDto(i.Key, i.DefaultLabel, i.Flow, i.DefaultLabel)).ToList(),
            sheet.Amounts.Select(a => new PlannedCashAmountDto(a.LineItemKey, a.Week, a.Amount)).ToList());
    }

    public async Task<IReadOnlyList<PlannedCashAmountDto>> ListAmountsAsync(CancellationToken cancellationToken = default)
    {
        var amounts = await recurring.ListAsync(cancellationToken);
        return amounts.Select(a => new PlannedCashAmountDto(a.LineItemKey, a.WeekNumber, a.Amount)).ToList();
    }

    public async Task<PlannedCashSheetDto> SetAsync(
        SetPlannedCashRequest request, string actor, CancellationToken cancellationToken = default)
    {
        await recurring.SetAsync(
            new SetRecurringRequest(
                CashflowLineItemCatalog.MigrateLegacyKey(request.CategoryKey),
                request.Amount,
                request.Week,
                request.RepeatWeekly),
            actor,
            cancellationToken);
        return await GetAsync(cancellationToken);
    }
}
