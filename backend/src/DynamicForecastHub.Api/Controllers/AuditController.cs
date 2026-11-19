using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/audit")]
public sealed class AuditController(IAuditService audit) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int take = 100, CancellationToken ct = default) =>
        Ok(await audit.ListRecentAsync(Math.Clamp(take, 1, 500), ct));
}
