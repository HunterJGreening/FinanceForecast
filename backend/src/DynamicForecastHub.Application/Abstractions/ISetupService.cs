namespace DynamicForecastHub.Application.Abstractions;

public interface ISetupService
{
    Task<ForecastSetupDto> GetAsync(CancellationToken cancellationToken = default);
    Task<ForecastSetupDto> UpdateAsync(UpdateForecastSetupRequest request, string actor, CancellationToken cancellationToken = default);
    Task<Domain.Entities.ForecastSetup> GetEntityAsync(CancellationToken cancellationToken = default);
    Task<CashflowCategorySet> GetCategorySetAsync(CancellationToken cancellationToken = default);
}

public sealed record UpdateForecastSetupRequest(
    string? BusinessName = null,
    string? Currency = null,
    DateOnly? Week1Commencing = null,
    decimal? OpeningCash = null,
    decimal? MinimumCashBuffer = null,
    int? LastClosedWeek = null,
    int? ArLagDays = null,
    int? ApLagDays = null,
    IReadOnlyDictionary<string, string>? LineItemLabels = null,
    decimal? StatementClosingBalance = null,
    IReadOnlyList<CustomCashflowLineItemDto>? CustomLineItems = null,
    IReadOnlyList<string>? HiddenLineItemKeys = null);

public sealed record ForecastSetupDto(
    string BusinessName,
    string Currency,
    DateOnly Week1Commencing,
    bool Week1IsMonday,
    decimal OpeningCash,
    decimal MinimumCashBuffer,
    int LastClosedWeek,
    int ArLagDays,
    int ApLagDays,
    IReadOnlyDictionary<string, string> LineItemLabels,
    IReadOnlyList<CashflowLineItemDto> LineItems,
    IReadOnlyList<DateOnly> WeekCommencingDates,
    decimal? StatementClosingBalance,
    SetupHealthDto Health,
    IReadOnlyList<CustomCashflowLineItemDto> CustomLineItems,
    IReadOnlyList<string> HiddenLineItemKeys);

public sealed record SetupHealthDto(
    string Week1MondayCheck,
    int ActiveManualAdjustments,
    int ActiveAdjustmentsOutsideWindow,
    decimal? LowestRollingClosingCash,
    int? WeeksBelowBuffer,
    int LockedSnapshotWeeks,
    string? ArReconcileCheck,
    string? ApReconcileCheck,
    int BankDefaultedCount,
    int BankOutsideWindowCount,
    int BankPossibleDuplicateCount,
    decimal? BankBalanceDifference);
