namespace DynamicForecastHub.Application.Abstractions;

/// <summary>Persistent Excel-table style column maps for AR/AP import when auto-detect fails.</summary>
public interface IColumnConfigService
{
    Task<ColumnConfigSheetDto> GetAsync(string side, CancellationToken cancellationToken = default);
    Task<ColumnConfigSheetDto> SaveAsync(string side, SaveColumnConfigRequest request, string actor, CancellationToken cancellationToken = default);
}

public sealed record ColumnConfigColumnDto(
    string Id,
    string TargetField,
    string DisplayName,
    string? SourceHeader,
    bool Enabled,
    int SortOrder);

public sealed record ColumnConfigSheetDto(
    string Side,
    IReadOnlyList<ColumnConfigColumnDto> Columns);

public sealed record SaveColumnConfigRequest(IReadOnlyList<ColumnConfigColumnDto> Columns);
