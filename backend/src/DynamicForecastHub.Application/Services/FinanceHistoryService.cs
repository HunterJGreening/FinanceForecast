using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class FinanceHistoryService(IAppDbContext db) : IFinanceHistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<FinanceHistoryWeekSummaryDto>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await db.FinanceHistoryWeeks.AsNoTracking()
            .OrderByDescending(h => h.WeekCommencing)
            .ToListAsync(cancellationToken);

        return rows.Select(h => new FinanceHistoryWeekSummaryDto(
            h.Id,
            h.WeekCommencing,
            h.OpeningCash,
            h.ClosingCash,
            h.NetCash,
            h.Source,
            h.ClosedAt,
            h.ClosedBy)).ToList();
    }

    public async Task<FinanceHistoryWeekDetailDto?> GetAsync(
        DateOnly weekCommencing, CancellationToken cancellationToken = default)
    {
        var h = await db.FinanceHistoryWeeks.AsNoTracking()
            .FirstOrDefaultAsync(x => x.WeekCommencing == weekCommencing, cancellationToken);
        if (h is null) return null;

        var amounts = JsonSerializer.Deserialize<Dictionary<string, decimal>>(h.AmountsJson, JsonOptions)
                      ?? new Dictionary<string, decimal>();

        return new FinanceHistoryWeekDetailDto(
            h.Id,
            h.WeekCommencing,
            h.OpeningCash,
            h.ClosingCash,
            h.NetCash,
            h.Source,
            h.ClosedAt,
            h.ClosedBy,
            amounts);
    }
}
