namespace DynamicForecastHub.Application.Abstractions;

public interface IVarianceService
{
    Task<VarianceSheetDto> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record VarianceSheetDto(
    IReadOnlyList<DateOnly> WeekCommencingDates,
    IReadOnlyList<bool> WeekClosed,
    IReadOnlyList<string> ForecastBasis,
    IReadOnlyList<VarianceRowDto> Rows,
    IReadOnlyList<decimal?> ForecastClosing,
    IReadOnlyList<decimal?> ActualClosing,
    IReadOnlyList<decimal?> ClosingVariance,
    IReadOnlyList<decimal?> NetVariancePctOfForecast = null!,
    IReadOnlyList<decimal?> ForecastNetCashFlow = null!,
    IReadOnlyList<decimal?> ActualNetCashFlow = null!);

public sealed record VarianceRowDto(
    string CategoryKey,
    string Label,
    string Kind,
    IReadOnlyList<decimal?> WeekAmounts,
    decimal Total);
