using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/lineage")]
public sealed class LineageController(ILineageService lineage) : ControllerBase
{
    [HttpGet("{entityType}/{id:guid}")]
    public async Task<IActionResult> Get(string entityType, Guid id, CancellationToken ct)
    {
        var path = await lineage.GetPathAsync(entityType, id, ct);
        return path is null ? NotFound() : Ok(path);
    }
}
