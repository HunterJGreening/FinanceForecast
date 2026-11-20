using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Abstractions;

public interface IForecastEngine
{
    Task<ForecastRun> RunAsync(string actor, CancellationToken cancellationToken = default);
}

public interface IForecastQueryService
{
    Task<ForecastLatestDto?> GetLatestAsync(ForecastScenario? scenario, CancellationToken cancellationToken = default);
    Task<ForecastSheetDto?> GetLatestSheetAsync(ForecastScenario scenario, CancellationToken cancellationToken = default);
    /// <summary>
    /// Excel-style category × week cashflow.
    /// layer: base | recurring | adjustments | adjusted | rolling (default rolling).
    /// </summary>
    Task<CashflowSheetDto?> GetLatestCashflowAsync(
        ForecastScenario scenario,
        string? layer = null,
        CancellationToken cancellationToken = default);
    Task<ForecastAdjustment> CreateAdjustmentAsync(CreateAdjustmentRequest request, string actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ForecastAdjustment>> ListAdjustmentsAsync(CancellationToken cancellationToken = default);
}

public sealed record CreateAdjustmentRequest(
    Guid ForecastLineId,
    decimal NewAmount,
    string Reason,
    int? NewWeek = null);

public sealed record ForecastLatestDto(
    Guid RunId,
    DateTimeOffset CreatedAt,
    DateOnly AsOfDate,
    decimal OpeningCash,
    ForecastScenario? ScenarioFilter,
    IReadOnlyList<ForecastLineDto> Lines,
    ForecastSheetDto? Sheet);

public sealed record ForecastLineDto(
    Guid Id,
    DateOnly PeriodEnd,
    int HorizonDays,
    int WeekNumber,
    ForecastCategory Category,
    ForecastScenario Scenario,
    ForecastFlow Flow,
    decimal BaseAmount,
    decimal EffectiveAmount,
    bool HasAdjustment,
    string PartyName,
    string InvoiceNumber,
    string Label,
    string Explanation,
    string? SourceType,
    Guid? SourceId,
    bool IsPrediction = false);

public sealed record ForecastSheetDto(
    Guid RunId,
    DateOnly AsOfDate,
    decimal OpeningCash,
    ForecastScenario Scenario,
    IReadOnlyList<ForecastWeekColumnDto> Weeks,
    IReadOnlyList<ForecastSheetRowDto> Rows,
    IReadOnlyList<ForecastWeeklyTotalDto> WeeklyTotals,
    IReadOnlyList<ForecastContributorDto> WeekContributors);

public sealed record ForecastWeekColumnDto(int Week, DateOnly PeriodEnd);

public sealed record ForecastSheetRowDto(
    string RowKey,
    ForecastFlow Flow,
    string PartyName,
    string InvoiceNumber,
    string? SourceType,
    Guid? SourceId,
    IReadOnlyList<ForecastSheetCellDto> Cells,
    decimal Total,
    decimal HistoricalAmount = 0,
    Guid? HistoricalLineId = null);

public sealed record ForecastSheetCellDto(
    int Week,
    decimal BaseAmount,
    decimal EffectiveAmount,
    Guid LineId,
    bool HasAdjustment,
    bool IsPrediction = false);

public sealed record ForecastWeeklyTotalDto(
    int Week,
    DateOnly PeriodEnd,
    decimal Inflows,
    decimal Outflows,
    decimal Net,
    decimal ClosingCash);

public sealed record ForecastContributorDto(
    int Week,
    ForecastFlow Flow,
    string PartyName,
    string InvoiceNumber,
    decimal Amount,
    Guid LineId);

public enum CashflowRowKind
{
    Opening,
    Inflow,
    InflowTotal,
    Outflow,
    OutflowTotal,
    Net,
    Closing,
    Headroom,
    Basis
}

public sealed record CashflowSheetDto(
    Guid RunId,
    DateOnly AsOfDate,
    DateOnly Week1Commencing,
    decimal OpeningCash,
    decimal MinimumCashBuffer,
    ForecastScenario Scenario,
    string Layer,
    string TruthModel,
    IReadOnlyList<ForecastWeekColumnDto> Weeks,
    IReadOnlyList<bool> WeekClosed,
    IReadOnlyList<CashflowRowDto> Rows,
    IReadOnlyList<CashflowContributorDto> Contributors);

/// <summary>One figure that feeds a cashflow cell (Excel-style formula input).</summary>
public sealed record CashflowFormulaInputDto(
    string Label,
    decimal Amount,
    /// <summary>base | manual | actuals | row | setup | combined</summary>
    string Role);

/// <summary>Excel-style formula + source figures for one week cell.</summary>
public sealed record CashflowCellFormulaDto(
    string Formula,
    IReadOnlyList<CashflowFormulaInputDto> Inputs);

public sealed record CashflowRowDto(
    string CategoryKey,
    string Label,
    CashflowRowKind Kind,
    bool IsPlaceholder,
    bool IsEditable,
    IReadOnlyList<decimal> WeekAmounts,
    decimal Total,
    /// <summary>Per-week formula provenance (length 13). Empty for Basis.</summary>
    IReadOnlyList<CashflowCellFormulaDto>? WeekFormulas = null);

public sealed record CashflowContributorDto(
    string CategoryKey,
    int Week,
    ForecastFlow Flow,
    string PartyName,
    string InvoiceNumber,
    decimal Amount,
    Guid LineId,
    bool HasAdjustment,
    DateOnly? InvoiceDate = null,
    DateOnly? DueDate = null,
    string? ReviewSide = null,
    string? PartyExternalId = null,
    string? Currency = null,
    decimal? FxRateToAud = null,
    int? DaysUntilDue = null,
    int? DaysOutstanding = null);
