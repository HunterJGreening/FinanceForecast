using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/column-config")]
public sealed class ColumnConfigController(IColumnConfigService columns) : ControllerBase
{
    [HttpGet("{side}")]
    public async Task<IActionResult> Get(string side, CancellationToken ct) =>
        Ok(await columns.GetAsync(side, ct));

    [HttpPut("{side}")]
    public async Task<IActionResult> Save(string side, [FromBody] SaveColumnConfigRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await columns.SaveAsync(side, request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
