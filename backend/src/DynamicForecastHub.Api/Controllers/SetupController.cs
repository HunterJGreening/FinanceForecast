using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/setup")]
public sealed class SetupController(ISetupService setup, IOverrideService overrides, IForecastEngine engine) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var dto = await setup.GetAsync(ct);
        var summaries = await overrides.GetSummariesAsync(ct);
        // Enrich health with AR/AP reconcile
        var health = dto.Health with
        {
            ArReconcileCheck = Math.Abs(summaries.ArReconcileDiff) < 0.5m ? "OK" : "CHECK AR",
            ApReconcileCheck = Math.Abs(summaries.ApReconcileDiff) < 0.5m ? "OK" : "CHECK AP"
        };
        return Ok(dto with { Health = health });
    }

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateForecastSetupRequest request, CancellationToken ct)
    {
        try
        {
            var actor = User.Identity?.Name ?? "unknown";
            var dto = await setup.UpdateAsync(request, actor, ct);
            // Opening cash, lags, and week-1 must rebuild the schedule immediately.
            await engine.RunAsync(actor, ct);
            return Ok(dto);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
