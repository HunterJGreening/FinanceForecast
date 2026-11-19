namespace DynamicForecastHub.Application.Abstractions;

public interface IManualAdjustmentService
{
    Task<IReadOnlyList<ManualAdjustmentDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<ManualAdjustmentDto> CreateAsync(CreateManualAdjustmentRequest request, string actor, CancellationToken cancellationToken = default);
    Task<ManualAdjustmentDto> SetStatusAsync(Guid id, string status, string actor, CancellationToken cancellationToken = default);
    Task<decimal[]> SumActiveByLineAsync(string lineItemKey, CancellationToken cancellationToken = default);

    /// <summary>Named typed rows on Adjusted Forecast (party-style under a line item).</summary>
    Task<IReadOnlyList<NamedManualLineDto>> ListNamedLinesAsync(CancellationToken cancellationToken = default);
    Task<NamedManualLineDto> CreateNamedLineAsync(CreateNamedManualLineRequest request, string actor, CancellationToken cancellationToken = default);
    Task<NamedManualLineDto> UpsertNamedCellAsync(UpsertNamedManualCellRequest request, string actor, CancellationToken cancellationToken = default);
    Task RemoveNamedLineAsync(string lineItemKey, string name, string actor, CancellationToken cancellationToken = default);
}

public sealed record CreateManualAdjustmentRequest(
    int WeekNumber,
    string LineItemKey,
    decimal Amount,
    string Reason,
    DateOnly? LoggedDate = null);

public sealed record ManualAdjustmentDto(
    Guid Id,
    DateOnly LoggedDate,
    int WeekNumber,
    string LineItemKey,
    string Label,
    decimal Amount,
    string Reason,
    string Status,
    string LoggedBy,
    DateTimeOffset CreatedAt,
    string WindowCheck);

public sealed record CreateNamedManualLineRequest(
    string LineItemKey,
    string Name,
    int? WeekNumber = null,
    decimal? Amount = null);

public sealed record UpsertNamedManualCellRequest(
    string LineItemKey,
    string Name,
    int WeekNumber,
    decimal Amount);

public sealed record NamedManualLineDto(
    string LineItemKey,
    string Name,
    IReadOnlyList<decimal> WeekAmounts,
    decimal Total);