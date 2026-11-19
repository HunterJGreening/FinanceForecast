namespace DynamicForecastHub.Application.Abstractions;

public interface ILineageService
{
    Task<LineagePathDto?> GetPathAsync(string entityType, Guid id, CancellationToken cancellationToken = default);
}

public sealed record LineagePathDto(
    string RootEntityType,
    Guid RootEntityId,
    IReadOnlyList<LineageNodeDto> Nodes);

public sealed record LineageNodeDto(
    string EntityType,
    Guid EntityId,
    string Label,
    string? Detail,
    decimal? Amount,
    string? ParentEntityType,
    Guid? ParentEntityId);
