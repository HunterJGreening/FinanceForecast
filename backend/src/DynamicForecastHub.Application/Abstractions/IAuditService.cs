using DynamicForecastHub.Domain.Entities;

namespace DynamicForecastHub.Application.Abstractions;

public interface IAuditService
{
    Task WriteAsync(string actor, string action, string entityType, Guid? entityId, object? details = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditEvent>> ListRecentAsync(int take = 100, CancellationToken cancellationToken = default);
}
