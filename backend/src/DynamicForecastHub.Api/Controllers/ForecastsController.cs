using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/forecasts")]
public sealed class ForecastsController(
    IForecastEngine engine,
    IForecastQueryService queries,
    IExcelImportService excel,
    IPaymentHistoryCsvImportService paymentCsv,
    IDataSourceConnectionService connections,
    IPlannedCashService plannedCash) : ControllerBase
{
    [HttpPost("run")]
    public async Task<IActionResult> Run(CancellationToken ct)
    {
        var run = await engine.RunAsync(User.Identity?.Name ?? "unknown", ct);
        return Ok(new
        {
            run.Id,
            run.CreatedAt,
            run.AsOfDate,
            run.OpeningCash,
            run.Status,
            LineCount = run.Lines.Count
        });
    }

    [HttpGet("latest")]
    public async Task<IActionResult> Latest([FromQuery] ForecastScenario? scenario, CancellationToken ct)
    {
        var latest = await queries.GetLatestAsync(scenario, ct);
        return latest is null ? NotFound(new { message = "No forecast run yet." }) : Ok(latest);
    }

    [HttpGet("latest/sheet")]
    public async Task<IActionResult> LatestSheet([FromQuery] ForecastScenario scenario = ForecastScenario.Expected, CancellationToken ct = default)
    {
        var sheet = await queries.GetLatestSheetAsync(scenario, ct);
        return sheet is null ? NotFound(new { message = "No forecast run yet." }) : Ok(sheet);
    }

    /// <summary>Excel-style category × week cashflow. layer=base|recurring|adjustments|adjusted|rolling</summary>
    [HttpGet("latest/cashflow")]
    public async Task<IActionResult> LatestCashflow(
        [FromQuery] ForecastScenario scenario = ForecastScenario.Expected,
        [FromQuery] string layer = "rolling",
        CancellationToken ct = default)
    {
        var sheet = await queries.GetLatestCashflowAsync(scenario, layer, ct);
        return sheet is null ? NotFound(new { message = "No forecast run yet." }) : Ok(sheet);
    }

    /// <summary>
    /// Builds a fresh schedule workbook (Receivables + Payables). Prefer PushSpreadsheet for write-back.
    /// </summary>
    [HttpGet("latest/schedule.xlsx")]
    public async Task<IActionResult> DownloadSchedule(
        [FromQuery] ForecastScenario scenario = ForecastScenario.Expected,
        CancellationToken ct = default)
    {
        var sheet = await queries.GetLatestSheetAsync(scenario, ct);
        if (sheet is null) return NotFound(new { message = "No forecast run yet." });

        var bytes = excel.BuildScheduleWorkbook(sheet);
        var name = $"payment-schedule-{scenario}-{sheet.AsOfDate:yyyyMMdd}.xlsx";
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            name);
    }

    /// <summary>
    /// Pushes the schedule into the caller's file. The active data source (header badge)
    /// decides the file type: CSV when that source is a payment CSV, Excel when it is a workbook.
    /// </summary>
    [HttpPost("latest/schedule/push-excel")]
    [HttpPost("latest/schedule/update-excel")] // alias for older clients
    [RequestSizeLimit(80_000_000)]
    public async Task<IActionResult> PushSpreadsheet(
        IFormFile file,
        [FromQuery] ForecastScenario scenario = ForecastScenario.Expected,
        [FromQuery] string side = "both",
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Choose the CSV or Excel file to push into." });

        var status = await connections.GetStatusAsync(ct);
        var expected = ActiveFileKind(status);
        var uploaded = UploadedFileKind(file.FileName);
        var csvSide = ParseCsvSide(side);

        if (expected == "other")
        {
            return BadRequest(new
            {
                message = "The data source in use has no CSV or Excel file to push into."
            });
        }

        if (expected == "csv" && uploaded != "csv")
        {
            var name = CsvPushHint(status, csvSide);
            return BadRequest(new { message = $"The data source in use is CSV ({name}). Choose that CSV file." });
        }

        if (expected == "xlsx" && uploaded != "xlsx")
            return BadRequest(new { message = "The data source in use is Excel. Choose your .xlsx workbook." });

        if (uploaded is null)
        {
            return BadRequest(new
            {
                message = expected == "csv"
                    ? "Choose a .csv file."
                    : "Choose a .csv or .xlsx file."
            });
        }

        var sheet = await queries.GetLatestSheetAsync(scenario, ct);
        if (sheet is null) return NotFound(new { message = "No forecast run yet. Run the schedule first." });

        await using var stream = file.OpenReadStream();
        if (uploaded == "csv")
        {
            try
            {
                var (bytes, rowsUpdated) = paymentCsv.UpdateExistingCsv(stream, sheet, csvSide);
                if (rowsUpdated == 0)
                    return BadRequest(new
                    {
                        message =
                            "No CSV rows matched the schedule. Need an invoice/bill/document column plus a due date or amount column."
                    });

                Response.Headers["X-Rows-Updated"] = rowsUpdated.ToString();
                // Same name as the file the user chose so the client can rewrite in place.
                var csvName = Path.GetFileName(file.FileName);
                if (string.IsNullOrWhiteSpace(csvName)) csvName = "payments.csv";
                if (!csvName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
                    && !csvName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    csvName = Path.GetFileNameWithoutExtension(csvName) + ".csv";
                return File(bytes, "text/csv", csvName);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        var cashflow = await queries.GetLatestCashflowAsync(scenario, "adjusted", ct);
        var (xlsxBytes, xlsxRows) = excel.UpdateExistingWorkbook(stream, sheet, cashflow);
        if (xlsxRows == 0)
            return BadRequest(new
            {
                message =
                    "No rows matched the schedule and no cashflow sheet was written. Need invoice columns or allow Cashflow/Actuals write-back."
            });

        Response.Headers["X-Rows-Updated"] = xlsxRows.ToString();
        var xlsxName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(xlsxName)) xlsxName = "spreadsheet.xlsx";
        if (!xlsxName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            xlsxName = Path.GetFileNameWithoutExtension(xlsxName) + ".xlsx";
        return File(
            xlsxBytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            xlsxName);
    }

    /// <summary>csv, xlsx, or other (Business Central / demo — nothing to write into).</summary>
    private static string? ActiveFileKind(DataSourceStatusDto status)
    {
        if (string.Equals(status.ActiveSource, "PaymentHistoryCsv", StringComparison.OrdinalIgnoreCase))
            return "csv";
        if (string.Equals(status.ActiveSource, "ExcelUpload", StringComparison.OrdinalIgnoreCase))
            return "xlsx";
        if (string.Equals(status.ActiveSource, "BusinessCentral", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status.ActiveSource, "MockBusinessCentral", StringComparison.OrdinalIgnoreCase))
            return "other";
        return null;
    }

    private static string? UploadedFileKind(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        if (ext.Equals(".csv", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".txt", StringComparison.OrdinalIgnoreCase))
            return "csv";
        if (ext.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            return "xlsx";
        return null;
    }

    private static PaymentCsvSide ParseCsvSide(string? side) =>
        side?.Trim().ToLowerInvariant() switch
        {
            "ar" or "receivables" or "sales" => PaymentCsvSide.Ar,
            "ap" or "payables" or "purchases" => PaymentCsvSide.Ap,
            _ => PaymentCsvSide.Both
        };

    private static string CsvPushHint(DataSourceStatusDto status, PaymentCsvSide side) =>
        side switch
        {
            PaymentCsvSide.Ar => status.CsvArFileName
                                 ?? status.CsvFileName
                                 ?? "your AR payment CSV",
            PaymentCsvSide.Ap => status.CsvApFileName
                                 ?? status.CsvFileName
                                 ?? "your AP payment CSV",
            _ => status.CsvFileName
                 ?? string.Join(" · ", new[] { status.CsvArFileName, status.CsvApFileName }
                     .Where(n => !string.IsNullOrWhiteSpace(n)))
                 ?? "your payment CSV"
        };

    [HttpGet("planned-cash")]
    public async Task<IActionResult> GetPlannedCash(CancellationToken ct) =>
        Ok(await plannedCash.GetAsync(ct));

    /// <summary>
    /// Enter a planned amount for utilities / tax / debt / etc. (or planned inflows).
    /// Use repeatWeekly to fill every week; amount 0 clears.
    /// </summary>
    [HttpPost("planned-cash")]
    public async Task<IActionResult> SetPlannedCash([FromBody] SetPlannedCashRequest request, CancellationToken ct)
    {
        try
        {
            var sheet = await plannedCash.SetAsync(request, User.Identity?.Name ?? "unknown", ct);
            return Ok(sheet);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("adjustments")]
    public async Task<IActionResult> Adjust([FromBody] CreateAdjustmentRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest(new { message = "Reason is required." });

        var adj = await queries.CreateAdjustmentAsync(request, User.Identity?.Name ?? "unknown", ct);
        return Ok(adj);
    }

    [HttpGet("adjustments")]
    public async Task<IActionResult> ListAdjustments(CancellationToken ct) =>
        Ok(await queries.ListAdjustmentsAsync(ct));
}
