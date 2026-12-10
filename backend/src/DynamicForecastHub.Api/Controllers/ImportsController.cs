using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/imports")]
public sealed class ImportsController(
    IMockBcImportService importService,
    IForecastEngine engine,
    IImportHistoryService history,
    AppDbContext db) : ControllerBase
{
    [HttpPost("run")]
    public async Task<IActionResult> Run(CancellationToken ct)
    {
        var actor = User.Identity?.Name ?? "unknown";
        var batch = await importService.RunImportAsync(actor, ct);
        await engine.RunAsync(actor, ct);
        return Ok(batch);
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var batches = await db.ImportBatches
            .AsNoTracking()
            .OrderByDescending(b => b.StartedAt)
            .Take(20)
            .ToListAsync(ct);
        return Ok(batches);
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken ct) =>
        Ok(await history.ListAsync(ct));

    [HttpGet("history/{batchId:guid}")]
    public async Task<IActionResult> HistoryDetail(Guid batchId, CancellationToken ct)
    {
        var detail = await history.GetAsync(batchId, ct);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpGet("latest")]
    public async Task<IActionResult> Latest(CancellationToken ct)
    {
        var batch = await db.ImportBatches
            .AsNoTracking()
            .OrderByDescending(b => b.StartedAt)
            .FirstOrDefaultAsync(ct);
        return batch is null ? NotFound() : Ok(batch);
    }
}
