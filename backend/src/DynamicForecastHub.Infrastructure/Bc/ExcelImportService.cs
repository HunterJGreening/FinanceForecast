using System.Globalization;
using System.Text.Json;
using ClosedXML.Excel;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Infrastructure.Bc;

public sealed class ExcelImportService(
    IOpenItemImportWriter writer,
    IDataSourceConnectionService connections) : IExcelImportService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly string[] ArHeaders =
    [
        "ExternalId", "InvoiceNumber", "CustomerExternalId", "CustomerName",
        "InvoiceDate", "DueDate", "Amount", "RemainingAmount"
    ];

    private static readonly string[] ApHeaders =
    [
        "ExternalId", "InvoiceNumber", "VendorExternalId", "VendorName",
        "InvoiceDate", "DueDate", "Amount", "RemainingAmount"
    ];

    public byte[] BuildArTemplate() => BuildTemplate("Receivables", ArHeaders);
    public byte[] BuildApTemplate() => BuildTemplate("Payables", ApHeaders);

    public byte[] BuildScheduleWorkbook(ForecastSheetDto sheet)
    {
        var weekEnds = sheet.Weeks.ToDictionary(w => w.Week, w => w.PeriodEnd);
        var arRows = new List<object[]>();
        var apRows = new List<object[]>();

        foreach (var row in sheet.Rows)
        {
            if (IsHistoricalRow(row)) continue;

            foreach (var cell in row.Cells)
            {
                if (cell.IsPrediction || cell.EffectiveAmount <= 0) continue;
                if (!weekEnds.TryGetValue(cell.Week, out var due)) continue;

                var amount = Math.Round(cell.EffectiveAmount, 2);
                var invoiceDate = due.AddDays(-14);
                if (invoiceDate < sheet.AsOfDate.AddDays(-90))
                    invoiceDate = sheet.AsOfDate;

                var externalId = row.SourceId is { } sid
                    ? $"{sid:N}-W{cell.Week}"
                    : $"{row.Flow}-{SanitizeId(row.InvoiceNumber)}-W{cell.Week}";
                var partyId = SanitizeId(row.PartyName);

                if (row.Flow == ForecastFlow.Inflow)
                {
                    arRows.Add(
                    [
                        externalId,
                        row.InvoiceNumber,
                        partyId,
                        row.PartyName,
                        invoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        amount,
                        amount
                    ]);
                }
                else if (row.Flow == ForecastFlow.Outflow)
                {
                    apRows.Add(
                    [
                        externalId,
                        row.InvoiceNumber,
                        partyId.StartsWith("V-", StringComparison.OrdinalIgnoreCase) ? partyId : $"V-{partyId}",
                        row.PartyName,
                        invoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        amount,
                        amount
                    ]);
                }
            }
        }

        using var wb = new XLWorkbook();
        WriteSheet(wb, "Receivables", ArHeaders, arRows);
        WriteSheet(wb, "Payables", ApHeaders, apRows);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public (byte[] Content, int RowsUpdated) UpdateExistingWorkbook(
        Stream workbook,
        ForecastSheetDto sheet,
        CashflowSheetDto? cashflow = null)
    {
        var schedule = BuildScheduleLookup(sheet);
        using var wb = new XLWorkbook(workbook);
        var updated = 0;

        foreach (var ws in wb.Worksheets)
        {
            var map = BuildHeaderMap(ws.Row(1));
            if (map.Count == 0) continue;

            var invoiceCol = FindCol(map, "invoicenumber", "invoiceno", "invoice", "billno", "billnumber",
                "documentno", "documentnumber", "externalid");
            if (invoiceCol is null) continue;

            var dueCol = FindCol(map, "duedate", "netduedate", "paymentdue", "paymentduedate");
            var amountCol = FindCol(map, "amount", "invoiceamount", "total", "totalamount");
            var remainingCol = FindCol(map, "remainingamount", "amountdue", "balance", "outstanding", "openamount");
            if (dueCol is null && amountCol is null && remainingCol is null) continue;

            var last = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (var r = 2; r <= last; r++)
            {
                var inv = ws.Cell(r, invoiceCol.Value).GetFormattedString()?.Trim();
                if (string.IsNullOrWhiteSpace(inv)) continue;
                if (!TryMatchSchedule(schedule, inv, out var due, out var amount)) continue;

                if (dueCol is not null)
                    ws.Cell(r, dueCol.Value).Value = due.ToDateTime(TimeOnly.MinValue);
                if (amountCol is not null)
                    ws.Cell(r, amountCol.Value).Value = amount;
                if (remainingCol is not null)
                    ws.Cell(r, remainingCol.Value).Value = amount;
                updated++;
            }
        }

        if (cashflow is not null)
            updated += WriteOrUpdateCashflowSheet(wb, cashflow);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return (ms.ToArray(), updated);
    }

    /// <summary>
    /// Writes values to App_Cashflow (or Cashflow) only — never overwrites Excel Actuals/Forecast formula sheets.
    /// </summary>
    private static int WriteOrUpdateCashflowSheet(XLWorkbook wb, CashflowSheetDto cashflow)
    {
        IXLWorksheet? target = null;
        foreach (var ws in wb.Worksheets)
        {
            var name = ws.Name.Trim();
            if (name.Equals("App_Cashflow", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Cashflow", StringComparison.OrdinalIgnoreCase))
            {
                target = ws;
                break;
            }
        }

        target ??= wb.Worksheets.Add("App_Cashflow");
        target.Clear();

        target.Cell(1, 1).Value = "Category";
        for (var w = 0; w < cashflow.Weeks.Count; w++)
        {
            var week = cashflow.Weeks[w];
            target.Cell(1, w + 2).Value = $"Week {week.Week}";
            target.Cell(2, w + 2).Value = week.PeriodEnd.ToString("dd-MMM");
        }
        target.Cell(1, cashflow.Weeks.Count + 2).Value = "Total";
        target.Row(1).Style.Font.Bold = true;

        var rowIdx = 3;
        foreach (var row in cashflow.Rows)
        {
            target.Cell(rowIdx, 1).Value = row.Label;
            for (var w = 0; w < row.WeekAmounts.Count; w++)
                target.Cell(rowIdx, w + 2).Value = row.WeekAmounts[w];
            target.Cell(rowIdx, row.WeekAmounts.Count + 2).Value = row.Total;
            if (row.Kind is CashflowRowKind.InflowTotal or CashflowRowKind.OutflowTotal
                or CashflowRowKind.Net or CashflowRowKind.Closing or CashflowRowKind.Opening)
                target.Row(rowIdx).Style.Font.Bold = true;
            rowIdx++;
        }

        target.Columns().AdjustToContents();
        return cashflow.Rows.Count;
    }

    private static Dictionary<string, (DateOnly Due, decimal Amount)> BuildScheduleLookup(ForecastSheetDto sheet)
    {
        var weekEnds = sheet.Weeks.ToDictionary(w => w.Week, w => w.PeriodEnd);
        var map = new Dictionary<string, (DateOnly Due, decimal Amount)>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in sheet.Rows)
        {
            if (IsHistoricalRow(row)) continue;

            // Prefer the real settle cell (non-prediction); fall back to largest amount.
            var cells = row.Cells
                .Where(c => c.EffectiveAmount > 0 && weekEnds.ContainsKey(c.Week))
                .OrderBy(c => c.IsPrediction ? 1 : 0)
                .ThenByDescending(c => c.EffectiveAmount)
                .ToList();
            if (cells.Count == 0) continue;

            var cell = cells[0];
            var due = weekEnds[cell.Week];
            var amount = Math.Round(cell.EffectiveAmount, 2);
            // Recurring PAYROLL/RENT: sum weeks into one amount, due = first week with amount.
            if (row.InvoiceNumber is "PAYROLL" or "RENT")
            {
                amount = Math.Round(
                    row.Cells.Where(c => !c.IsPrediction && c.EffectiveAmount > 0).Sum(c => c.EffectiveAmount), 2);
                if (amount <= 0) amount = Math.Round(row.Cells.Sum(c => c.EffectiveAmount), 2);
            }

            foreach (var key in ScheduleKeys(row.InvoiceNumber, row.SourceId))
                map[key] = (due, amount);
        }

        return map;
    }

    private static IEnumerable<string> ScheduleKeys(string invoiceNumber, Guid? sourceId)
    {
        yield return NormalizeKey(invoiceNumber);
        if (sourceId is { } sid)
        {
            yield return NormalizeKey(sid.ToString("N"));
            yield return NormalizeKey(sid.ToString("D"));
        }
    }

    private static bool TryMatchSchedule(
        Dictionary<string, (DateOnly Due, decimal Amount)> schedule,
        string invoiceOrExternalId,
        out DateOnly due,
        out decimal amount)
    {
        due = default;
        amount = 0;
        var key = NormalizeKey(invoiceOrExternalId);
        if (schedule.TryGetValue(key, out var hit))
        {
            due = hit.Due;
            amount = hit.Amount;
            return true;
        }

        // External ids like CSV-AR-12345 or GUID-W3 — match trailing invoice token.
        foreach (var (k, v) in schedule)
        {
            if (key.EndsWith(k, StringComparison.OrdinalIgnoreCase)
                || k.EndsWith(key, StringComparison.OrdinalIgnoreCase)
                || key.Contains(k, StringComparison.OrdinalIgnoreCase))
            {
                due = v.Due;
                amount = v.Amount;
                return true;
            }
        }

        return false;
    }

    private static string NormalizeKey(string value) =>
        new string(value.Trim().ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static int? FindCol(Dictionary<string, int> map, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (map.TryGetValue(key, out var col)) return col;
        }
        return null;
    }

    private static bool IsHistoricalRow(ForecastSheetRowDto row) =>
        row.InvoiceNumber is "HIST-AR" or "HIST-AP"
        || row.PartyName.Contains("Historical", StringComparison.OrdinalIgnoreCase);

    private static string SanitizeId(string value)
    {
        var chars = value.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').Take(40).ToArray();
        return chars.Length == 0 ? "PARTY" : new string(chars);
    }

    private static void WriteSheet(XLWorkbook wb, string name, string[] headers, List<object[]> rows)
    {
        var ws = wb.Worksheets.Add(name);
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;
        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                var v = rows[r][c];
                if (v is decimal d) ws.Cell(r + 2, c + 1).Value = d;
                else ws.Cell(r + 2, c + 1).Value = v?.ToString() ?? "";
            }
        }
        ws.Columns().AdjustToContents();
    }

    public ExcelPreviewResult PreviewAr(Stream stream, ExcelImportOptions? options = null) =>
        Preview(stream, isAr: true, options);
    public ExcelPreviewResult PreviewAp(Stream stream, ExcelImportOptions? options = null) =>
        Preview(stream, isAr: false, options);

    public async Task<ImportBatch> CommitArAsync(
        Stream stream,
        string actor,
        ExcelImportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var invoices = ParseSales(stream, options);
        var status = await connections.GetStatusAsync(cancellationToken);
        // Follow-up Excel AR keeps existing Excel AP; switching from CSV/BC wipes everything.
        if (string.Equals(status.ActiveSource, "ExcelUpload", StringComparison.OrdinalIgnoreCase))
            await writer.ClearArDatasetAsync(cancellationToken);
        else
            await writer.ClearOperationalDatasetAsync(cancellationToken);

        var batch = await writer.BeginBatchAsync("ExcelUpload", cancellationToken: cancellationToken);
        try
        {
            var asOf = DateOnly.FromDateTime(DateTime.UtcNow.Date);
            batch.SalesInvoiceCount = await writer.UpsertSalesAsync(invoices, batch.Id, asOf, cancellationToken);
            await writer.CompleteBatchAsync(batch, actor,
                $"Excel AR import: {batch.SalesInvoiceCount} invoices (other side kept when already on Excel).", cancellationToken);
            return batch;
        }
        catch (Exception ex)
        {
            await writer.FailBatchAsync(batch, ex.Message, cancellationToken);
            throw;
        }
    }

    public async Task<ImportBatch> CommitApAsync(
        Stream stream,
        string actor,
        ExcelImportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var invoices = ParsePurchases(stream, options);
        var status = await connections.GetStatusAsync(cancellationToken);
        // Switching from CSV/BC → wipe everything; follow-up Excel AP keeps Excel AR.
        if (string.Equals(status.ActiveSource, "ExcelUpload", StringComparison.OrdinalIgnoreCase))
            await writer.ClearApDatasetAsync(cancellationToken);
        else
            await writer.ClearOperationalDatasetAsync(cancellationToken);

        var batch = await writer.BeginBatchAsync("ExcelUpload", cancellationToken: cancellationToken);
        try
        {
            var asOf = DateOnly.FromDateTime(DateTime.UtcNow.Date);
            batch.PurchaseInvoiceCount = await writer.UpsertPurchasesAsync(invoices, batch.Id, asOf, cancellationToken);
            await writer.CompleteBatchAsync(batch, actor,
                $"Excel AP import: {batch.PurchaseInvoiceCount} invoices (prior dataset cleared as needed).", cancellationToken);
            return batch;
        }
        catch (Exception ex)
        {
            await writer.FailBatchAsync(batch, ex.Message, cancellationToken);
            throw;
        }
    }

    private static byte[] BuildTemplate(string sheetName, string[] headers)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];
        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static readonly (string Field, string Role, bool Required)[] ArFieldDefs =
    [
        ("ExternalId", "Stable source key", true),
        ("InvoiceNumber", "Invoice id on cashflow line", true),
        ("CustomerExternalId", "Customer id", false),
        ("CustomerName", "Party name on cashflow (inflow)", true),
        ("InvoiceDate", "Invoice date (aging)", true),
        ("DueDate", "Cash date → 13-week column", true),
        ("Amount", "Invoice total", false),
        ("RemainingAmount", "Amount placed into forecast weeks", true),
    ];

    private static readonly (string Field, string Role, bool Required)[] ApFieldDefs =
    [
        ("ExternalId", "Stable source key", true),
        ("InvoiceNumber", "Invoice id on cashflow line", true),
        ("VendorExternalId", "Vendor id", false),
        ("VendorName", "Party name on cashflow (outflow)", true),
        ("InvoiceDate", "Invoice date (aging)", true),
        ("DueDate", "Cash date → 13-week column", true),
        ("Amount", "Invoice total", false),
        ("RemainingAmount", "Amount placed into forecast weeks", true),
    ];

    /// <summary>CSV-parity aliases keyed by AR/AP target field (normalized header forms).</summary>
    private static readonly Dictionary<string, string[]> FieldAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ExternalId"] =
        [
            "externalid", "documentno", "documentnumber", "docno", "txnid", "transactionid", "id"
        ],
        ["InvoiceNumber"] =
        [
            "invoicenumber", "invoiceno", "invoice", "invoicenum", "billno", "billnumber", "bill",
            "documentno", "documentnumber", "docno", "vendorbill", "supplierinvoice", "apinvoice",
            "arinvoice", "ref", "reference", "referenceno"
        ],
        ["CustomerExternalId"] =
        [
            "customerexternalid", "customerid", "customerno", "customernumber", "custnum",
            "accountid", "accountno", "partyid", "partyno", "entityid"
        ],
        ["VendorExternalId"] =
        [
            "vendorexternalid", "vendorid", "vendorno", "vendornumber", "supplierid", "supplierno",
            "suppliernumber", "partyid", "partyno", "entityid", "accountid", "accountno"
        ],
        ["CustomerName"] =
        [
            "customername", "customer", "custname", "partyname", "party", "name", "company", "companyname"
        ],
        ["VendorName"] =
        [
            "vendorname", "vendor", "suppliername", "supplier", "partyname", "party", "name", "company",
            "companyname"
        ],
        ["InvoiceDate"] =
        [
            "invoicedate", "docdate", "documentdate", "billdate", "postingdate", "transactiondate",
            "issuedate", "createddate", "date"
        ],
        ["DueDate"] =
        [
            "duedate", "netduedate", "paymentdue", "paymentduedate", "maturitydate", "duedt"
        ],
        ["Amount"] =
        [
            "amount", "invoiceamount", "totalamount", "grossamount", "netamount", "paymentamount",
            "billamount", "value", "total"
        ],
        ["RemainingAmount"] =
        [
            "remainingamount", "remaining", "amountdue", "balance", "outstanding", "openamount", "unpaid"
        ],
    };

    private static ExcelPreviewResult Preview(Stream stream, bool isAr, ExcelImportOptions? options)
    {
        options ??= new ExcelImportOptions();
        try
        {
            using var wb = new XLWorkbook(stream);
            var sheets = ListSheets(wb);
            if (sheets.Count == 0)
            {
                return new ExcelPreviewResult(0, [], [], ["Workbook has no worksheets."], [],
                    [], "", Math.Max(1, options.HeaderRow), []);
            }

            var ws = ResolveSheet(wb, options.SheetName);
            var headerRow = Math.Max(1, options.HeaderRow);
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
            if (lastCol == 0 || lastRow == 0)
            {
                return new ExcelPreviewResult(0, [], [], ["Selected sheet is empty."], [],
                    sheets, ws.Name, headerRow, []);
            }

            var headerCells = ReadHeaderCells(ws, headerRow, lastCol);
            var headers = headerCells.Select(h => h.Raw).ToList();
            var fieldMap = BuildFieldColumnMap(headerCells, isAr, options.ColumnMap);
            var defs = isAr ? ArFieldDefs : ApFieldDefs;

            var errors = new List<string>();
            foreach (var def in defs.Where(d => d.Required))
            {
                if (!fieldMap.ContainsKey(def.Field)
                    && !(def.Field == "ExternalId" && fieldMap.ContainsKey("InvoiceNumber")))
                    errors.Add($"Missing column: {def.Field}");
            }

            var gridRows = BuildGridRows(ws, headerRow, lastRow, lastCol);
            var samples = new List<IReadOnlyDictionary<string, string>>();
            var dataStart = headerRow + 1;
            var rowCount = Math.Max(0, lastRow - headerRow);
            for (var r = dataStart; r <= Math.Min(lastRow, dataStart + 4); r++)
            {
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in headerCells)
                    dict[h.Raw] = ws.Cell(r, h.Col).GetFormattedString() ?? "";
                samples.Add(dict);
            }

            var sample0 = samples.FirstOrDefault();
            var mappings = defs.Select(def =>
            {
                fieldMap.TryGetValue(def.Field, out var hit);
                string? sample = null;
                if (hit.Raw is not null && sample0 is not null)
                    sample0.TryGetValue(hit.Raw, out sample);
                return new FieldMappingDto(
                    def.Field,
                    def.Role,
                    hit.Raw,
                    string.IsNullOrWhiteSpace(sample) ? null : sample,
                    def.Required,
                    hit.Raw is not null);
            }).ToList();

            return new ExcelPreviewResult(
                rowCount, headers, samples, errors, mappings, sheets, ws.Name, headerRow, gridRows);
        }
        catch (Exception ex)
        {
            return new ExcelPreviewResult(0, [], [], [ex.Message], [], [], "", Math.Max(1, options.HeaderRow), []);
        }
    }

    private static List<ExcelSheetInfo> ListSheets(XLWorkbook wb)
    {
        var list = new List<ExcelSheetInfo>();
        var i = 0;
        foreach (var ws in wb.Worksheets)
        {
            var usedRows = ws.LastRowUsed()?.RowNumber() ?? 0;
            var usedCols = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
            list.Add(new ExcelSheetInfo(ws.Name, i++, usedRows, usedCols));
        }
        return list;
    }

    private static IXLWorksheet ResolveSheet(XLWorkbook wb, string? sheetName)
    {
        if (!string.IsNullOrWhiteSpace(sheetName))
        {
            var named = wb.Worksheets.FirstOrDefault(w =>
                string.Equals(w.Name, sheetName, StringComparison.OrdinalIgnoreCase));
            if (named is not null) return named;
        }

        return wb.Worksheets.FirstOrDefault(w => w.LastRowUsed() is not null)
               ?? wb.Worksheets.First();
    }

    private static List<(string Raw, int Col, string Norm)> ReadHeaderCells(
        IXLWorksheet ws, int headerRow, int lastCol)
    {
        var list = new List<(string Raw, int Col, string Norm)>();
        for (var c = 1; c <= lastCol; c++)
        {
            var raw = (ws.Cell(headerRow, c).GetFormattedString() ?? "").Trim();
            if (string.IsNullOrWhiteSpace(raw)) continue;
            list.Add((raw, c, NormalizeHeader(raw)));
        }
        return list;
    }

    private static IReadOnlyList<IReadOnlyList<string>> BuildGridRows(
        IXLWorksheet ws, int headerRow, int lastRow, int lastCol)
    {
        const int maxRows = 12;
        var start = Math.Max(1, headerRow);
        var end = Math.Min(lastRow, start + maxRows - 1);
        var rows = new List<IReadOnlyList<string>>();
        for (var r = start; r <= end; r++)
        {
            var cells = new string[lastCol];
            for (var c = 1; c <= lastCol; c++)
                cells[c - 1] = ws.Cell(r, c).GetFormattedString() ?? "";
            rows.Add(cells);
        }
        return rows;
    }

    /// <summary>
    /// Auto-map by CSV-parity aliases, then apply optional targetField → raw header overrides.
    /// </summary>
    private static Dictionary<string, (string Raw, int Col)> BuildFieldColumnMap(
        List<(string Raw, int Col, string Norm)> headers,
        bool isAr,
        IReadOnlyDictionary<string, string>? columnMap)
    {
        var defs = isAr ? ArFieldDefs : ApFieldDefs;
        var used = new HashSet<int>();
        var result = new Dictionary<string, (string Raw, int Col)>(StringComparer.OrdinalIgnoreCase);

        foreach (var def in defs)
        {
            if (!FieldAliases.TryGetValue(def.Field, out var aliases)) continue;
            (string Raw, int Col, string Norm)? hit = null;

            foreach (var alias in aliases.OrderByDescending(a => a.Length))
            {
                var exact = headers.FirstOrDefault(h => !used.Contains(h.Col) && h.Norm == alias);
                if (exact.Raw is not null)
                {
                    hit = exact;
                    break;
                }
            }

            if (hit is null)
            {
                var dateField = def.Field is "InvoiceDate" or "DueDate";
                foreach (var alias in aliases.Where(a => a.Length >= 5).OrderByDescending(a => a.Length))
                {
                    var candidate = headers.FirstOrDefault(h =>
                        !used.Contains(h.Col)
                        && h.Norm.Length >= alias.Length
                        && (h.Norm.EndsWith(alias, StringComparison.Ordinal)
                            || h.Norm.StartsWith(alias, StringComparison.Ordinal))
                        && (dateField || !LooksLikeDateHeader(h.Norm)));
                    if (candidate.Raw is not null)
                    {
                        hit = candidate;
                        break;
                    }
                }
            }

            if (hit is { } found)
            {
                result[def.Field] = (found.Raw, found.Col);
                used.Add(found.Col);
            }
        }

        if (columnMap is not null)
        {
            foreach (var (target, sourceHeader) in columnMap)
            {
                if (string.IsNullOrWhiteSpace(target)) continue;
                if (string.IsNullOrWhiteSpace(sourceHeader))
                {
                    result.Remove(target);
                    continue;
                }

                var norm = NormalizeHeader(sourceHeader);
                var match = headers.FirstOrDefault(h =>
                    string.Equals(h.Raw, sourceHeader, StringComparison.OrdinalIgnoreCase)
                    || h.Norm == norm);
                if (match.Raw is null) continue;

                // Free previous column claimed by this target, then claim match (may steal from another field).
                if (result.TryGetValue(target, out var prev))
                    used.Remove(prev.Col);

                var stolen = result
                    .Where(kv => kv.Value.Col == match.Col && !string.Equals(kv.Key, target, StringComparison.OrdinalIgnoreCase))
                    .Select(kv => kv.Key)
                    .ToList();
                foreach (var key in stolen)
                    result.Remove(key);

                result[target] = (match.Raw, match.Col);
                used.Add(match.Col);
            }
        }

        return result;
    }

    private static bool LooksLikeDateHeader(string norm) =>
        norm.Contains("date", StringComparison.Ordinal)
        || norm.EndsWith("dt", StringComparison.Ordinal);

    private static List<BcSalesInvoice> ParseSales(Stream stream, ExcelImportOptions? options)
    {
        options ??= new ExcelImportOptions();
        using var wb = new XLWorkbook(stream);
        var ws = ResolveSheet(wb, options.SheetName);
        var headerRow = Math.Max(1, options.HeaderRow);
        var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        var headerCells = ReadHeaderCells(ws, headerRow, lastCol);
        var fieldMap = BuildFieldColumnMap(headerCells, isAr: true, options.ColumnMap);
        var list = new List<BcSalesInvoice>();
        var last = ws.LastRowUsed()?.RowNumber() ?? headerRow;
        for (var r = headerRow + 1; r <= last; r++)
        {
            var externalId = CellByField(ws, r, fieldMap, "ExternalId")
                             ?? CellByField(ws, r, fieldMap, "InvoiceNumber");
            if (string.IsNullOrWhiteSpace(externalId)) continue;
            var invNo = CellByField(ws, r, fieldMap, "InvoiceNumber") ?? externalId;
            var amount = ParseDecimal(CellByField(ws, r, fieldMap, "Amount"));
            var remaining = ParseDecimal(CellByField(ws, r, fieldMap, "RemainingAmount"));
            if (remaining == 0 && amount != 0) remaining = amount;
            list.Add(new BcSalesInvoice
            {
                ExternalId = externalId,
                InvoiceNumber = invNo,
                CustomerExternalId = CellByField(ws, r, fieldMap, "CustomerExternalId") ?? "",
                CustomerName = CellByField(ws, r, fieldMap, "CustomerName") ?? "",
                InvoiceDate = ParseDate(CellByField(ws, r, fieldMap, "InvoiceDate")),
                DueDate = ParseDate(CellByField(ws, r, fieldMap, "DueDate")),
                Amount = amount,
                RemainingAmount = remaining,
                SourcePayloadJson = JsonSerializer.Serialize(
                    new { source = "excel", sheet = ws.Name, headerRow, row = r }, JsonOptions)
            });
        }
        return list;
    }

    private static List<BcPurchaseInvoice> ParsePurchases(Stream stream, ExcelImportOptions? options)
    {
        options ??= new ExcelImportOptions();
        using var wb = new XLWorkbook(stream);
        var ws = ResolveSheet(wb, options.SheetName);
        var headerRow = Math.Max(1, options.HeaderRow);
        var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        var headerCells = ReadHeaderCells(ws, headerRow, lastCol);
        var fieldMap = BuildFieldColumnMap(headerCells, isAr: false, options.ColumnMap);
        var list = new List<BcPurchaseInvoice>();
        var last = ws.LastRowUsed()?.RowNumber() ?? headerRow;
        for (var r = headerRow + 1; r <= last; r++)
        {
            var externalId = CellByField(ws, r, fieldMap, "ExternalId")
                             ?? CellByField(ws, r, fieldMap, "InvoiceNumber");
            if (string.IsNullOrWhiteSpace(externalId)) continue;
            var invNo = CellByField(ws, r, fieldMap, "InvoiceNumber") ?? externalId;
            var amount = ParseDecimal(CellByField(ws, r, fieldMap, "Amount"));
            var remaining = ParseDecimal(CellByField(ws, r, fieldMap, "RemainingAmount"));
            if (remaining == 0 && amount != 0) remaining = amount;
            list.Add(new BcPurchaseInvoice
            {
                ExternalId = externalId,
                InvoiceNumber = invNo,
                VendorExternalId = CellByField(ws, r, fieldMap, "VendorExternalId") ?? "",
                VendorName = CellByField(ws, r, fieldMap, "VendorName") ?? "",
                InvoiceDate = ParseDate(CellByField(ws, r, fieldMap, "InvoiceDate")),
                DueDate = ParseDate(CellByField(ws, r, fieldMap, "DueDate")),
                Amount = amount,
                RemainingAmount = remaining,
                SourcePayloadJson = JsonSerializer.Serialize(
                    new { source = "excel", sheet = ws.Name, headerRow, row = r }, JsonOptions)
            });
        }
        return list;
    }

    private static string? CellByField(
        IXLWorksheet ws,
        int row,
        Dictionary<string, (string Raw, int Col)> fieldMap,
        string field)
    {
        if (!fieldMap.TryGetValue(field, out var hit)) return null;
        var v = ws.Cell(row, hit.Col).GetFormattedString()?.Trim();
        return string.IsNullOrWhiteSpace(v) ? null : v;
    }

    private static Dictionary<string, int> BuildHeaderMap(IXLRow headerRow)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cell in headerRow.CellsUsed())
        {
            var raw = cell.GetString().Trim();
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var key = NormalizeHeader(raw);
            map[key] = cell.Address.ColumnNumber;
        }
        return map;
    }

    private static string NormalizeHeader(string raw) =>
        new string(raw.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c)).ToArray());

    private static DateOnly ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return DateOnly.FromDateTime(DateTime.UtcNow.Date);
        if (DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        if (DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dt))
            return DateOnly.FromDateTime(dt);
        if (double.TryParse(value, out var oa))
            return DateOnly.FromDateTime(DateTime.FromOADate(oa));
        return DateOnly.FromDateTime(DateTime.UtcNow.Date);
    }

    private static decimal ParseDecimal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0m;
        var cleaned = value.Replace("$", "").Replace(",", "").Trim();
        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0m;
    }
}
