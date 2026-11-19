namespace DynamicForecastHub.Application.Abstractions;

public interface IActualsService
{
    Task<ActualsSheetDto> GetAsync(CancellationToken cancellationToken = default);
}

public sealed record ActualsSheetDto(
    DateOnly Week1Commencing,
    int LastClosedWeek,
    IReadOnlyList<DateOnly> WeekCommencingDates,
    IReadOnlyList<bool> WeekClosed,
    IReadOnlyList<ActualsRowDto> Rows,
    IReadOnlyList<decimal?> NetBankActivityOpenWeeks,
    IReadOnlyList<int?> BankLineCountsOpenWeeks);

public sealed record ActualsRowDto(
    string CategoryKey,
    string Label,
    string Kind,
    IReadOnlyList<decimal?> WeekAmounts,
    decimal Total);
