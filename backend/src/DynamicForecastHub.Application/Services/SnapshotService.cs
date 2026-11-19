using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicForecastHub.Application.Services;

public sealed class SnapshotService(
    IAppDbContext db,
    IAuditService audit,
    ISetupService setupService,
    IServiceProvider services) : ISnapshotService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SnapshotsSheetDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var snaps = await db.ForecastSnapshots.AsNoTracking().ToListAsync(cancellationToken);
        var byWeek = snaps.ToDictionary(s => s.WeekNumber);

        var weeks = new List<SnapshotWeekDto>();
        var statuses = new List<string>();
        for (var w = 1; w <= 13; w++)
        {
            if (byWeek.TryGetValue(w, out var snap))
            {
                var amounts = JsonSerializer.Deserialize<Dictionary<string, decimal>>(snap.AmountsJson, JsonOptions)
                              ?? new Dictionary<string, decimal>();
                weeks.Add(new SnapshotWeekDto(w, true, amounts));
                statuses.Add("Locked");
            }
            else
            {
                weeks.Add(new SnapshotWeekDto(w, false, null));
                statuses.Add("Live");
            }
        }

        return new SnapshotsSheetDto(
            Enumerable.Range(1, 13).Select(setup.WeekCommencing).ToList(),
            statuses,
            weeks);
    }

    public async Task<SnapshotsSheetDto> LockWeekAsync(
        int weekNumber, string actor, CancellationToken cancellationToken = default)
    {
        if (weekNumber is < 1 or > 13)
            throw new InvalidOperationException("Week must be between 1 and 13.");

        var setup = await setupService.GetEntityAsync(cancellationToken);
        // Resolve lazily to avoid scoped circular DI with ForecastQueryService.
        var forecasts = services.GetRequiredService<IForecastQueryService>();
        var cashflow = await forecasts.GetLatestCashflowAsync(
            ForecastScenario.Expected, "rolling", cancellationToken)
            ?? throw new InvalidOperationException("No forecast run yet. Run the schedule first.");

        var amounts = new Dictionary<string, decimal>();
        foreach (var row in cashflow.Rows)
        {
            if (row.WeekAmounts.Count >= weekNumber)
                amounts[row.CategoryKey] = row.WeekAmounts[weekNumber - 1];
        }

        var existing = await db.ForecastSnapshots
            .FirstOrDefaultAsync(s => s.WeekNumber == weekNumber, cancellationToken);
        if (existing is null)
        {
            existing = new ForecastSnapshot { WeekNumber = weekNumber };
            db.ForecastSnapshots.Add(existing);
        }

        existing.WeekCommencing = setup.WeekCommencing(weekNumber);
        existing.AmountsJson = JsonSerializer.Serialize(amounts, JsonOptions);
        existing.LockedAt = DateTimeOffset.UtcNow;
        existing.LockedBy = actor;

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Snapshot.Lock", nameof(ForecastSnapshot), existing.Id,
            new { weekNumber }, cancellationToken);
        return await GetAsync(cancellationToken);
    }

    public async Task UnlockWeekAsync(int weekNumber, string actor, CancellationToken cancellationToken = default)
    {
        var existing = await db.ForecastSnapshots
            .FirstOrDefaultAsync(s => s.WeekNumber == weekNumber, cancellationToken);
        if (existing is null) return;
        db.ForecastSnapshots.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Snapshot.Unlock", nameof(ForecastSnapshot), existing.Id,
            new { weekNumber }, cancellationToken);
    }
}
