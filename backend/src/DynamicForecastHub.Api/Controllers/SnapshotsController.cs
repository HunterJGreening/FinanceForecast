using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/snapshots")]
public sealed class SnapshotsController(ISnapshotService snapshots) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await snapshots.GetAsync(ct));

    [HttpPost("{weekNumber:int}/lock")]
    public async Task<IActionResult> Lock(int weekNumber, CancellationToken ct)
    {
        try
        {
            return Ok(await snapshots.LockWeekAsync(weekNumber, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{weekNumber:int}/unlock")]
    public async Task<IActionResult> Unlock(int weekNumber, CancellationToken ct)
    {
        await snapshots.UnlockWeekAsync(weekNumber, User.Identity?.Name ?? "unknown", ct);
        return Ok(await snapshots.GetAsync(ct));
    }
}
