namespace DynamicForecastHub.Application.Abstractions;

public sealed record FinanceHistoryWeekSummaryDto(
    Guid Id,
    DateOnly WeekCommencing,
    decimal OpeningCash,
    decimal ClosingCash,
    decimal NetCash,
    string Source,
    DateTimeOffset ClosedAt,
    string ClosedBy);

public sealed record FinanceHistoryWeekDetailDto(
    Guid Id,
    DateOnly WeekCommencing,
    decimal OpeningCash,
    decimal ClosingCash,
    decimal NetCash,
    string Source,
    DateTimeOffset ClosedAt,
    string ClosedBy,
    IReadOnlyDictionary<string, decimal> Amounts);

public interface IFinanceHistoryService
{
    Task<IReadOnlyList<FinanceHistoryWeekSummaryDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<FinanceHistoryWeekDetailDto?> GetAsync(DateOnly weekCommencing, CancellationToken cancellationToken = default);
}
