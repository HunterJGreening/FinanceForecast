using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ar")]
public sealed class ArController(IOpenItemReviewService reviews) : ControllerBase
{
    [HttpGet("items")]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await reviews.ListArAsync(ct));
}
