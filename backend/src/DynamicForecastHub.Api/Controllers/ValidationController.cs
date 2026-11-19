using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Enums;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/validation")]
public sealed class ValidationController(IValidationEngine engine, AppDbContext db) : ControllerBase
{
    [HttpPost("run")]
    public async Task<IActionResult> Run(CancellationToken ct)
    {
        var summary = await engine.RunAsync(User.Identity?.Name ?? "unknown", ct);
        return Ok(summary);
    }

    [HttpGet("results")]
    public async Task<IActionResult> Results(
        [FromQuery] ValidationStatus? status,
        [FromQuery] string? rule,
        CancellationToken ct)
    {
        var q = db.ValidationResults.AsNoTracking().AsQueryable();
        if (status is not null) q = q.Where(x => x.Status == status);
        if (!string.IsNullOrWhiteSpace(rule)) q = q.Where(x => x.RuleCode == rule);
        var results = await q.OrderByDescending(x => x.ValidatedAt).ThenBy(x => x.Status).ToListAsync(ct);
        return Ok(results);
    }
}
