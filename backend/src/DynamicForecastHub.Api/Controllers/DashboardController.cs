using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController(IDashboardService dashboard) : ControllerBase
{
    [HttpGet("executive")]
    public async Task<IActionResult> Executive(
        [FromQuery] ForecastScenario scenario = ForecastScenario.Expected,
        CancellationToken ct = default) =>
        Ok(await dashboard.GetExecutiveAsync(scenario, ct));
}
