using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/data-sources")]
public sealed class DataSourcesController(
    IExcelImportService excel,
    IPaymentHistoryCsvImportService paymentCsv,
    IDataSourceConnectionService connections,
    IBusinessCentralSettingsStore bcSettings,
    IBusinessCentralImportService bcImport,
    IForecastEngine engine) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct) =>
        Ok(await connections.GetStatusAsync(ct));

    [HttpPost("csv/payments/disconnect")]
    public async Task<IActionResult> DisconnectCsv(CancellationToken ct) =>
        Ok(await connections.DisconnectCsvAsync(User.Identity?.Name ?? "unknown", ct));

    [HttpPost("bc/disconnect")]
    public async Task<IActionResult> DisconnectBc(CancellationToken ct) =>
        Ok(await connections.DisconnectBusinessCentralAsync(User.Identity?.Name ?? "unknown", ct));

    [HttpGet("excel/templates/ar")]
    public IActionResult ArTemplate() =>
        File(excel.BuildArTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "ar-receivables-template.xlsx");

    [HttpGet("excel/templates/ap")]
    public IActionResult ApTemplate() =>
        File(excel.BuildApTemplate(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "ap-payables-template.xlsx");

    [HttpPost("excel/ar/preview")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> PreviewAr(
        IFormFile file,
        [FromForm] string? sheetName = null,
        [FromForm] int? headerRow = null,
        [FromForm] string? mappings = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "File required." });
        await using var stream = file.OpenReadStream();
        return Ok(excel.PreviewAr(stream, ParseExcelOptions(sheetName, headerRow, mappings)));
    }

    [HttpPost("excel/ap/preview")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> PreviewAp(
        IFormFile file,
        [FromForm] string? sheetName = null,
        [FromForm] int? headerRow = null,
        [FromForm] string? mappings = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "File required." });
        await using var stream = file.OpenReadStream();
        return Ok(excel.PreviewAp(stream, ParseExcelOptions(sheetName, headerRow, mappings)));
    }

    [HttpPost("excel/ar")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> CommitAr(
        IFormFile file,
        [FromForm] string? sheetName = null,
        [FromForm] int? headerRow = null,
        [FromForm] string? mappings = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "File required." });
        await using var stream = file.OpenReadStream();
        var actor = User.Identity?.Name ?? "unknown";
        var batch = await excel.CommitArAsync(
            stream, actor, ParseExcelOptions(sheetName, headerRow, mappings), ct);
        await connections.MarkActiveAsync("ExcelUpload", file.FileName, cancellationToken: ct);
        await engine.RunAsync(actor, ct);
        return Ok(batch);
    }

    [HttpPost("excel/ap")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> CommitAp(
        IFormFile file,
        [FromForm] string? sheetName = null,
        [FromForm] int? headerRow = null,
        [FromForm] string? mappings = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "File required." });
        await using var stream = file.OpenReadStream();
        var actor = User.Identity?.Name ?? "unknown";
        var batch = await excel.CommitApAsync(
            stream, actor, ParseExcelOptions(sheetName, headerRow, mappings), ct);
        await connections.MarkActiveAsync("ExcelUpload", file.FileName, cancellationToken: ct);
        await engine.RunAsync(actor, ct);
        return Ok(batch);
    }

    private static ExcelImportOptions ParseExcelOptions(string? sheetName, int? headerRow, string? mappingsJson) =>
        new(
            string.IsNullOrWhiteSpace(sheetName) ? null : sheetName.Trim(),
            headerRow is > 0 ? headerRow.Value : 1,
            ParseColumnMap(mappingsJson));

    [HttpPost("csv/payments/preview")]
    [RequestSizeLimit(80_000_000)]
    public async Task<IActionResult> PreviewPaymentCsv(
        IFormFile file,
        [FromQuery] string side = "both",
        [FromForm] string? mappings = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "File required." });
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
        if (file is null || file.Length == 0) return BadRequest(new { message = "File required." });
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

    [HttpGet("bc-settings")]
    public async Task<IActionResult> GetBcSettings(CancellationToken ct) =>
        Ok(await bcSettings.GetAsync(ct));

    [HttpPut("bc-settings")]
    public async Task<IActionResult> SaveBcSettings([FromBody] BusinessCentralSettingsUpdate update, CancellationToken ct)
    {
        await bcSettings.SaveAsync(update, ct);
        return Ok(await bcSettings.GetAsync(ct));
    }

    [HttpPost("bc/test")]
    public async Task<IActionResult> TestBc(CancellationToken ct) =>
        Ok(await bcImport.TestConnectionAsync(ct));

    /// <summary>BC API field → cashflow mapping preview (before import).</summary>
    [HttpGet("bc/field-map")]
    public IActionResult BcFieldMap() => Ok(bcImport.GetFieldMap());

    [HttpPost("bc/import")]
    public async Task<IActionResult> ImportBc(CancellationToken ct)
    {
        try
        {
            var actor = User.Identity?.Name ?? "unknown";
            var batch = await bcImport.ImportAsync(actor, ct);
            await engine.RunAsync(actor, ct);
            return Ok(batch);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(502, new { message = ex.Message });
        }
    }
}
