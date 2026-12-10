using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/history")]
public sealed class HistoryController(IFinanceHistoryService history) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await history.ListAsync(ct));

    [HttpGet("{weekCommencing}")]
    public async Task<IActionResult> Get(DateOnly weekCommencing, CancellationToken ct)
    {
        var detail = await history.GetAsync(weekCommencing, ct);
        return detail is null ? NotFound(new { message = "No archived week for that date." }) : Ok(detail);
    }
}
