using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Abstractions;

public interface IDashboardService
{
    Task<ExecutiveDashboardDto> GetExecutiveAsync(
        ForecastScenario scenario = ForecastScenario.Expected,
        CancellationToken cancellationToken = default);
}

public sealed record ExecutiveDashboardDto(
    DateTimeOffset GeneratedAt,
    Guid? ForecastRunId,
    ForecastScenario Scenario,
    decimal OpeningCash,
    decimal ClosingCashWeek13,
    decimal TotalInflows,
    decimal TotalOutflows,
    IReadOnlyList<KpiDto> Kpis,
    IReadOnlyList<ForecastWeeklyTotalDto> WeeklyTotals,
    IReadOnlyList<TopMoverDto> TopMovers,
    IReadOnlyList<DriverDto> Drivers,
    IReadOnlyList<ForecastContributorDto> WeekContributors,
    IReadOnlyList<ScenarioComparisonDto> ScenarioComparisons);

/// <summary>Low / mid / high (Conservative / Expected / Growth) snapshot for the dashboard.</summary>
public sealed record ScenarioComparisonDto(
    ForecastScenario Scenario,
    string Band,
    decimal OpeningCash,
    decimal ClosingCashWeek13,
    decimal TotalInflows,
    decimal TotalOutflows,
    decimal LowestWeeklyClosing,
    decimal HighestWeeklyClosing,
    IReadOnlyList<ScenarioWeekCloseDto> WeeklyClosingCash);

public sealed record ScenarioWeekCloseDto(int Week, decimal ClosingCash);

public sealed record KpiDto(string Key, string Label, decimal Value, string Unit, Guid? LineageLineId);
public sealed record DriverDto(string Label, string Detail, decimal Amount, string Direction, int Week, Guid? LineageLineId);
public sealed record TopMoverDto(
    string PartyName,
    string InvoiceNumber,
    ForecastFlow Flow,
    int Week,
    decimal Amount,
    Guid? LineageLineId);
