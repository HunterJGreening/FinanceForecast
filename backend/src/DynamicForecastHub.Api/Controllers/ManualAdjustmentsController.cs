using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/manual-adjustments")]
public sealed class ManualAdjustmentsController(IManualAdjustmentService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await service.ListAsync(ct));

    [HttpGet("named-lines")]
    public async Task<IActionResult> ListNamed(CancellationToken ct) =>
        Ok(await service.ListNamedLinesAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateManualAdjustmentRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await service.CreateAsync(request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("named-lines")]
    public async Task<IActionResult> CreateNamed([FromBody] CreateNamedManualLineRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await service.CreateNamedLineAsync(request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("named-lines/cell")]
    public async Task<IActionResult> UpsertNamedCell([FromBody] UpsertNamedManualCellRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await service.UpsertNamedCellAsync(request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("named-lines")]
    public async Task<IActionResult> RemoveNamed(
        [FromQuery] string lineItemKey,
        [FromQuery] string name,
        CancellationToken ct)
    {
        try
        {
            await service.RemoveNamedLineAsync(lineItemKey, name, User.Identity?.Name ?? "unknown", ct);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] StatusBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await service.SetStatusAsync(id, body.Status, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    public sealed record StatusBody(string Status);
}
