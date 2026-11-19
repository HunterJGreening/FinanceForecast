using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/overrides")]
public sealed class OverridesController(IOverrideService overrides, IForecastEngine engine) : ControllerBase
{
    [HttpGet("ar")]
    public async Task<IActionResult> ListAr(CancellationToken ct) => Ok(await overrides.ListArAsync(ct));

    [HttpPost("ar")]
    public async Task<IActionResult> UpsertAr([FromBody] UpsertArOverrideRequest request, CancellationToken ct)
    {
        try
        {
            var actor = User.Identity?.Name ?? "unknown";
            var dto = await overrides.UpsertArAsync(request, actor, ct);
            // Cash date / Include changes must reposition invoices immediately.
            var run = await engine.RunAsync(actor, ct);
            return Ok(new { overrideRow = dto, forecastRunId = run.Id, lineCount = run.Lines.Count });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("ap")]
    public async Task<IActionResult> ListAp(CancellationToken ct) => Ok(await overrides.ListApAsync(ct));

    [HttpPost("ap")]
    public async Task<IActionResult> UpsertAp([FromBody] UpsertApOverrideRequest request, CancellationToken ct)
    {
        try
        {
            var actor = User.Identity?.Name ?? "unknown";
            var dto = await overrides.UpsertApAsync(request, actor, ct);
            var run = await engine.RunAsync(actor, ct);
            return Ok(new { overrideRow = dto, forecastRunId = run.Id, lineCount = run.Lines.Count });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("summaries")]
    public async Task<IActionResult> Summaries(CancellationToken ct) =>
        Ok(await overrides.GetSummariesAsync(ct));
}
