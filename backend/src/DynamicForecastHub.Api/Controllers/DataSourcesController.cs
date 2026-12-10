using System.Text.Json;
using DynamicForecastHub.Api.Security;
using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/data-sources")]
public sealed class DataSourcesController(
    IPaymentHistoryCsvImportService paymentCsv,
    IDataSourceConnectionService connections,
    IForecastEngine engine) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct) =>
        Ok(await connections.GetStatusAsync(ct));

    [HttpPost("csv/payments/disconnect")]
    public async Task<IActionResult> DisconnectCsv(CancellationToken ct) =>
        Ok(await connections.DisconnectCsvAsync(User.Identity?.Name ?? "unknown", ct));

    [HttpPost("csv/payments/preview")]
    [RequestSizeLimit(80_000_000)]
    public async Task<IActionResult> PreviewPaymentCsv(
        IFormFile file,
        [FromQuery] string side = "both",
        [FromForm] string? mappings = null,
        CancellationToken ct = default)
    {
        if (UploadFileValidator.Validate(file, ".csv") is { } invalid) return invalid;
        await using var stream = file.OpenReadStream();
        return Ok(paymentCsv.Preview(stream, ParseCsvSide(side), ParseColumnMap(mappings)));
    }

    [HttpPost("csv/payments")]
    [RequestSizeLimit(80_000_000)]
    public async Task<IActionResult> CommitPaymentCsv(
        IFormFile file,
        [FromQuery] int take = 400,
        [FromQuery] string side = "both",
        [FromQuery] string replace = "side",
        [FromForm] string? mappings = null,
        CancellationToken ct = default)
    {
        if (UploadFileValidator.Validate(file, ".csv") is { } invalid) return invalid;
        try
        {
            await using var stream = file.OpenReadStream();
            var actor = User.Identity?.Name ?? "unknown";
            var batch = await paymentCsv.CommitAsync(
                stream,
                actor,
                file.FileName,
                take,
                ParseCsvSide(side),
                ParseReplaceScope(replace),
                ParseColumnMap(mappings),
                ct);
            await engine.RunAsync(actor, ct);
            return Ok(batch);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    private static IReadOnlyDictionary<string, string>? ParseColumnMap(string? mappingsJson)
    {
        if (string.IsNullOrWhiteSpace(mappingsJson)) return null;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(mappingsJson, JsonOptions);
            return parsed is { Count: > 0 } ? parsed : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static PaymentCsvSide ParseCsvSide(string? side) =>
        (side ?? "both").Trim().ToLowerInvariant() switch
        {
            "ar" => PaymentCsvSide.Ar,
            "ap" => PaymentCsvSide.Ap,
            _ => PaymentCsvSide.Both
        };

    private static PaymentCsvReplaceScope ParseReplaceScope(string? replace) =>
        (replace ?? "side").Trim().ToLowerInvariant() switch
        {
            "all" => PaymentCsvReplaceScope.All,
            "none" => PaymentCsvReplaceScope.None,
            _ => PaymentCsvReplaceScope.Side
        };
}
