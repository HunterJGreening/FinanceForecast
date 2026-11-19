using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Abstractions;

public interface IRecurringService
{
    Task<RecurringSheetDto> GetAsync(CancellationToken cancellationToken = default);
    Task<RecurringSheetDto> SetAsync(SetRecurringRequest request, string actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecurringAmount>> ListAsync(CancellationToken cancellationToken = default);
    Task AddLinesForScenarioAsync(
        ForecastRun run,
        ForecastScenario scenario,
        Domain.Entities.ForecastSetup setup,
        CancellationToken cancellationToken = default);
}

public sealed record SetRecurringRequest(
    string LineItemKey,
    decimal Amount,
    int? Week = null,
    bool RepeatWeekly = false);

public sealed record RecurringSheetDto(
    IReadOnlyList<CashflowLineItemDto> LineItems,
    IReadOnlyList<RecurringAmountDto> Amounts,
    IReadOnlyList<DateOnly> WeekCommencingDates);

public sealed record RecurringAmountDto(string LineItemKey, int Week, decimal Amount);
