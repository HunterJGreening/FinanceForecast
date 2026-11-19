using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ap")]
public sealed class ApController(IOpenItemReviewService reviews) : ControllerBase
{
    [HttpGet("items")]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await reviews.ListApAsync(ct));
}
