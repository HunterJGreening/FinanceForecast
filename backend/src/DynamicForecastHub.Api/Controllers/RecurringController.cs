using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/recurring")]
public sealed class RecurringController(IRecurringService recurring) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await recurring.GetAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Set([FromBody] SetRecurringRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await recurring.SetAsync(request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
