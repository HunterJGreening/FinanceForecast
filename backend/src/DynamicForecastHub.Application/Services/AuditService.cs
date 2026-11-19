using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class AuditService(IAppDbContext db) : IAuditService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task WriteAsync(
        string actor, string action, string entityType, Guid? entityId, object? details = null,
        CancellationToken cancellationToken = default)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            Actor = actor,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = details is null ? "{}" : JsonSerializer.Serialize(details, JsonOptions)
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditEvent>> ListRecentAsync(int take = 100, CancellationToken cancellationToken = default) =>
        await db.AuditEvents
            .AsNoTracking()
            .OrderByDescending(a => a.Timestamp)
            .Take(take)
            .ToListAsync(cancellationToken);
}
