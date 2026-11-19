using DynamicForecastHub.Domain.Enums;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/pipeline")]
public sealed class PipelineController(AppDbContext db) : ControllerBase
{
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        var lastImport = await db.ImportBatches.AsNoTracking()
            .OrderByDescending(b => b.StartedAt).FirstOrDefaultAsync(ct);
        var arPending = await db.ArOpenItems.CountAsync(x => x.ReviewStatus == ReviewStatus.Pending, ct);
        var apPending = await db.ApOpenItems.CountAsync(x => x.ReviewStatus == ReviewStatus.Pending, ct);
        var lastForecast = await db.ForecastRuns.AsNoTracking()
            .OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);

        string stage;
        if (lastImport is null) stage = "Import";
        else if (arPending + apPending > 0) stage = "Review";
        else if (lastForecast is null) stage = "Forecast";
        else stage = "Dashboard";

        return Ok(new
        {
            stage,
            stages = new[] { "Import", "Review", "Forecast", "Dashboard" },
            lastImportAt = lastImport?.CompletedAt ?? lastImport?.StartedAt,
            pendingReviews = arPending + apPending,
            lastForecastAt = lastForecast?.CreatedAt
        });
    }
}
