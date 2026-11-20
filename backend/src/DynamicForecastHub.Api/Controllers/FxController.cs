using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/fx")]
public sealed class FxController(IFxService fx) : ControllerBase
{
    [HttpGet("rates")]
    public async Task<IActionResult> Rates(CancellationToken ct) => Ok(await fx.ListRatesAsync(ct));

    [HttpPost("rates")]
    public async Task<IActionResult> UpsertRate([FromBody] UpsertFxRateRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await fx.UpsertRateAsync(request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("supplier-currencies")]
    public async Task<IActionResult> SupplierCurrencies(CancellationToken ct) =>
        Ok(await fx.ListSupplierCurrenciesAsync(ct));

    [HttpPost("supplier-currencies")]
    public async Task<IActionResult> UpsertSupplierCurrency(
        [FromBody] UpsertSupplierCurrencyRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await fx.UpsertSupplierCurrencyAsync(request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("supplier-currencies/{id:guid}")]
    public async Task<IActionResult> DeleteSupplierCurrency(Guid id, CancellationToken ct)
    {
        await fx.DeleteSupplierCurrencyAsync(id, User.Identity?.Name ?? "unknown", ct);
        return NoContent();
    }

    [HttpPost("refresh-ap")]
    public async Task<IActionResult> RefreshAp(CancellationToken ct)
    {
        await fx.RefreshApFxAsync(User.Identity?.Name ?? "unknown", ct);
        return Ok(new { status = "ok" });
    }

    [HttpPost("refresh-ar")]
    public async Task<IActionResult> RefreshAr(CancellationToken ct)
    {
        await fx.RefreshArFxAsync(User.Identity?.Name ?? "unknown", ct);
        return Ok(new { status = "ok" });
    }

    [HttpPost("refresh-all")]
    public async Task<IActionResult> RefreshAll(CancellationToken ct)
    {
        await fx.RefreshAllOpenItemFxAsync(User.Identity?.Name ?? "unknown", ct);
        return Ok(new { status = "ok" });
    }
}
