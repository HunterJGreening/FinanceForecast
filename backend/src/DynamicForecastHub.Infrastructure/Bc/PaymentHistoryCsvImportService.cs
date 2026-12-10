using System.Globalization;
using System.Text;
using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Infrastructure.Bc;

/// <summary>
/// Imports invoice/payment CSVs with flexible column names.
/// Rows are normalized to canonical labels (InvoiceNumber, PartyId, PartyName, Amount, …)
/// so Dataset.csv, AP bills, AR aging, and similar exports all work.
/// Side=Ar/Ap forces the panel; Side=Both classifies by payment method when present.
/// </summary>
public sealed class PaymentHistoryCsvImportService(
    IOpenItemImportWriter writer,
    IDataSourceConnectionService connections) : IPaymentHistoryCsvImportService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // Canonical field → accepted header aliases (normalized: letters+digits only).
    private static readonly Dictionary<string, string[]> FieldAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["InvoiceNumber"] =
        [
            "documentno", "document_no", "docno", "invoicenumber", "invoiceno", "invoice", "invoicenum",
            "billno", "billnumber", "bill", "vendorbill", "supplierinvoice", "apinvoice", "arinvoice",
            "ref", "reference", "referenceno", "txnid", "transactionid", "id"
        ],
        ["PartyId"] =
        [
            "custnum", "customerid", "customerno", "customernumber", "accountid", "accountno",
            "vendorid", "vendorno", "vendornumber", "supplierid", "supplierno", "suppliernumber",
            "partyid", "partyno", "entityid"
        ],
        ["PartyName"] =
        [
            "customername", "customer", "custname", "vendorname", "vendor", "suppliername", "supplier",
            "partyname", "party", "name", "company", "companyname"
        ],
        // Keep Amount distinct from RemainingAmount — "balance"/"outstanding" must not steal Amount
        // when both columns exist (push would leave Amount unchanged).
        ["Amount"] =
        [
            "amount", "invoiceamount", "totalamount", "grossamount", "netamount",
            "paymentamount", "billamount", "value", "total"
        ],
        ["RemainingAmount"] =
        [
            "remainingamount", "remaining", "amountdue", "balance", "outstanding", "openamount", "unpaid"
        ],
        ["InvoiceDate"] =
        [
            "docdate", "documentdate", "invoicedate", "billdate", "postingdate", "transactiondate",
            "issuedate", "createddate", "date"
        ],
        ["DueDate"] =
        [
            "netduedate", "duedate", "paymentdue", "paymentduedate", "maturitydate", "duedt"
        ],
        ["PaymentMethod"] =
        [
            "paymentmethoddescription", "paymentmethod", "paymethod", "method", "paymenttype", "clearmethod"
        ],
        ["PaymentTerm"] = ["paymentterm", "paymentterms", "terms", "term"],
        ["ClearingDate"] = ["clearingdate", "paymentdate", "paiddate", "settleddate"]
    };

    public PaymentCsvPreviewResult Preview(
        Stream stream,
        PaymentCsvSide side = PaymentCsvSide.Both,
        IReadOnlyDictionary<string, string>? columnMap = null)
    {
        try
        {
            var rawRows = ReadRows(stream);
            if (rawRows.Count == 0)
                return new PaymentCsvPreviewResult(0, 0, 0, [], [], [], ["No data rows found."], []);

            var headers = rawRows[0].Keys.ToList();
            var map = BuildColumnMap(headers, columnMap);
            var sampleRaw = rawRows.FirstOrDefault();
            var mappings = BuildFieldMappings(map, sampleRaw);
            // Always preview the file as-is (raw headers) so the grid matches tinted mapped columns.
            var rawSamples = rawRows.Take(5).ToList();
            if (!HasMinimumColumns(map))
            {
                return new PaymentCsvPreviewResult(rawRows.Count, 0, 0, headers, rawSamples, [],
                [
                    "Could not map invoice columns. Remap below: need an invoice/bill number (or id), an amount, and ideally a party + date. "
                    + "Accepted examples: Invoice/Bill/Document_No, Amount/Amount_Due/Balance, Vendor/Customer/Cust_Num, Due_Date/Invoice_Date."
                ],
                mappings);
            }

            var rows = NormalizeRows(rawRows, map);
            var (ar, ap) = ResolveSides(rows, side);
            var mapped = map
                .Where(kv => kv.Value is not null)
                .Select(kv => $"{kv.Key} ← {kv.Value}")
                .ToList();

            var notes = new List<string> { "Mapped columns: " + string.Join(", ", mapped) };
            notes.AddRange(side switch
            {
                PaymentCsvSide.Ar =>
                [
                    "Receivables panel: every valid row maps to AR (other side untouched on import).",
                    $"{ar.Count:n0} AR candidates from {rows.Count:n0} rows."
                ],
                PaymentCsvSide.Ap =>
                [
                    "Payables panel: every valid row maps to AP (other side untouched on import).",
                    $"{ap.Count:n0} AP candidates from {rows.Count:n0} rows."
                ],
                _ =>
                [
                    "AR = Direct Debits / No Payment Method (customer collections).",
                    "AP = Wire / Third Party / Regulatory (outflows & third-party settlements).",
                    $"Classified {ar.Count:n0} AR and {ap.Count:n0} AP from {rows.Count:n0} rows."
                ]
            });

            return new PaymentCsvPreviewResult(
                rows.Count,
                ar.Count,
                ap.Count,
                headers,
                rawSamples,
                notes,
                [],
                mappings);
        }
        catch (Exception ex)
        {
            return new PaymentCsvPreviewResult(0, 0, 0, [], [], [], [ex.Message], []);
        }
    }

    private static readonly Dictionary<string, (string Role, bool Required)> CashflowFieldMeta =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["InvoiceNumber"] = ("Invoice id on cashflow line", true),
            ["PartyId"] = ("Party id (customer / vendor)", false),
            ["PartyName"] = ("Party name on cashflow", true),
            ["Amount"] = ("Invoice total", true),
            ["RemainingAmount"] = ("Amount placed into forecast weeks", false),
            ["InvoiceDate"] = ("Invoice date (aging)", false),
            ["DueDate"] = ("Cash date → 13-week column", true),
            ["PaymentMethod"] = ("AR vs AP classification (when side = both)", false),
            ["PaymentTerm"] = ("Payment terms (reference)", false),
            ["ClearingDate"] = ("Cleared / paid date (history)", false),
        };

    private static IReadOnlyList<FieldMappingDto> BuildFieldMappings(
        Dictionary<string, string?> map,
        IReadOnlyDictionary<string, string>? sampleRow)
    {
        var list = new List<FieldMappingDto>();
        foreach (var field in FieldAliases.Keys)
        {
            var (role, required) = CashflowFieldMeta.TryGetValue(field, out var meta)
                ? meta
                : ("Maps into cashflow import", false);
            map.TryGetValue(field, out var source);
            string? sample = null;
            if (source is not null && sampleRow is not null)
                sampleRow.TryGetValue(source, out sample);
            list.Add(new FieldMappingDto(
                field,
                role,
                source,
                string.IsNullOrWhiteSpace(sample) ? null : sample,
                required,
                source is not null));
        }
        return list;
    }

    public async Task<ImportBatch> CommitAsync(
        Stream stream,
        string actor,
        string? fileName = null,
        int take = 400,
        PaymentCsvSide side = PaymentCsvSide.Both,
        PaymentCsvReplaceScope replace = PaymentCsvReplaceScope.Side,
        IReadOnlyDictionary<string, string>? columnMap = null,
        CancellationToken cancellationToken = default)
    {
        var rawRows = ReadRows(stream);
        if (rawRows.Count == 0)
            throw new InvalidOperationException("CSV has no data rows.");

        var map = BuildColumnMap(rawRows[0].Keys, columnMap);
        if (!HasMinimumColumns(map))
            throw new InvalidOperationException(
                "CSV columns could not be mapped. Remap in Preview mapping: need an invoice/bill id, an amount, and ideally party + date columns "
                + "(e.g. Invoice/Bill/Document_No, Amount/Balance, Vendor/Customer, Due_Date).");

        var rows = NormalizeRows(rawRows, map);
        take = Math.Clamp(take, 50, 2000);
        var asOf = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var (arRows, apRows) = ResolveSides(rows, side);

        int arTake;
        int apTake;
        if (side == PaymentCsvSide.Ar)
        {
            arTake = take;
            apTake = 0;
            apRows = [];
        }
        else if (side == PaymentCsvSide.Ap)
        {
            arTake = 0;
            apTake = take;
            arRows = [];
        }
        else
        {
            arTake = Math.Clamp((int)Math.Round(take * 0.65), 25, take - 25);
            apTake = Math.Clamp(take - arTake, 25, take);
            if (apRows.Count == 0) { arTake = take; apTake = 0; }
            if (arRows.Count == 0) { apTake = take; arTake = 0; }
        }

        var sales = MapToSalesInvoices(arRows, asOf, arTake);
        var purchases = MapToPurchaseInvoices(apRows, asOf, apTake);

        // If leftover demo/BC/Excel data is active, wipe everything before a side import.
        if (replace == PaymentCsvReplaceScope.Side)
        {
            var status = await connections.GetStatusAsync(cancellationToken);
            if (!string.Equals(status.ActiveSource, "PaymentHistoryCsv", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(status.ActiveSource, "None", StringComparison.OrdinalIgnoreCase)
                && status.ActiveSource is not null)
            {
                replace = PaymentCsvReplaceScope.All;
            }
            else if (status.ActiveSource is "None" or null
                     && (status.CsvArCount > 0 || status.CsvApCount > 0
                         || status.LatestBatch is not null))
            {
                // Orphaned seed/mock rows with no active CSV marker — full clear.
                replace = PaymentCsvReplaceScope.All;
            }
        }

        switch (replace)
        {
            case PaymentCsvReplaceScope.All:
                await writer.ClearOperationalDatasetAsync(cancellationToken);
                // Clear any leftover hist averages — schedule uses recent open items only.
                await writer.ReplaceHistoricalWeekStatsAsync([], cancellationToken);
                break;
            case PaymentCsvReplaceScope.None:
                break;
            default:
                if (side == PaymentCsvSide.Ar)
                    await writer.ClearArDatasetAsync(cancellationToken);
                else if (side == PaymentCsvSide.Ap)
                    await writer.ClearApDatasetAsync(cancellationToken);
                else
                    await writer.ClearOperationalDatasetAsync(cancellationToken);
                await writer.ReplaceHistoricalWeekStatsAsync([], cancellationToken);
                break;
        }

        var batch = await writer.BeginBatchAsync("PaymentHistoryCsv", fileName, cancellationToken);
        try
        {
            var customers = sales
                .GroupBy(i => i.CustomerExternalId)
                .Select(g => new BcCustomer
                {
                    ExternalId = g.Key,
                    Name = g.First().CustomerName,
                    AvgPaymentDays = 45,
                    SourcePayloadJson = "{}"
                })
                .ToList();

            var vendors = purchases
                .GroupBy(i => i.VendorExternalId)
                .Select(g => new BcVendor
                {
                    ExternalId = g.Key,
                    Name = g.First().VendorName,
                    AvgPaymentDays = 32,
                    SourcePayloadJson = "{}"
                })
                .ToList();

            if (customers.Count > 0)
                batch.CustomerCount = await writer.UpsertCustomersAsync(customers, batch.Id, cancellationToken);
            if (vendors.Count > 0)
                batch.VendorCount = await writer.UpsertVendorsAsync(vendors, batch.Id, cancellationToken);
            if (sales.Count > 0)
                batch.SalesInvoiceCount = await writer.UpsertSalesAsync(sales, batch.Id, asOf, cancellationToken);
            if (purchases.Count > 0)
                batch.PurchaseInvoiceCount = await writer.UpsertPurchasesAsync(purchases, batch.Id, asOf, cancellationToken);

            var sideLabel = side switch
            {
                PaymentCsvSide.Ar => "AR only",
                PaymentCsvSide.Ap => "AP only",
                _ => "AR+AP classified"
            };
            await writer.CompleteBatchAsync(
                batch,
                actor,
                $"Payment CSV ({sideLabel}): {batch.SalesInvoiceCount} AR + {batch.PurchaseInvoiceCount} AP from {rows.Count} rows "
                + $"(dates rebased to {asOf}).",
                cancellationToken);

            await connections.MarkActiveAsync(
                "PaymentHistoryCsv",
                fileName ?? "import.csv",
                csvSide: side,
                clearOtherCsvSide: replace == PaymentCsvReplaceScope.All && side is PaymentCsvSide.Ar or PaymentCsvSide.Ap,
                cancellationToken: cancellationToken);
            return batch;
        }
        catch (Exception ex)
        {
            await writer.FailBatchAsync(batch, ex.Message, cancellationToken);
            throw;
        }
    }

    public (byte[] Content, int RowsUpdated) UpdateExistingCsv(
        Stream csv,
        ForecastSheetDto sheet,
        PaymentCsvSide side = PaymentCsvSide.Both)
    {
        using var reader = new StreamReader(csv, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = reader.ReadToEnd();
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("CSV is empty.");

        var hadBom = text[0] == '\uFEFF';
        if (hadBom) text = text[1..];

        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n"
            : text.Contains('\r') ? "\r"
            : "\n";
        var delimiter = DetectDelimiter(text);
        var table = ParseTable(text, delimiter);
        if (table.Count == 0 || table[0].All(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("CSV has no header row.");

        var headers = DeduplicateHeaders(table[0]);
        var map = BuildColumnMap(headers);
        var invoiceHeader = map.GetValueOrDefault("InvoiceNumber");
        var dueHeader = map.GetValueOrDefault("DueDate");
        var amountHeader = map.GetValueOrDefault("Amount");
        var remainingHeader = map.GetValueOrDefault("RemainingAmount");

        if (invoiceHeader is null)
            throw new InvalidOperationException(
                "CSV needs an invoice, bill, or document number column to match the schedule.");
        if (dueHeader is null && amountHeader is null && remainingHeader is null)
            throw new InvalidOperationException(
                "CSV needs a due date or amount column to push into.");

        var invoiceCol = headers.FindIndex(h => string.Equals(h, invoiceHeader, StringComparison.OrdinalIgnoreCase));
        var dueCol = ColumnIndex(headers, dueHeader);
        var amountCols = new List<int>();
        var amountCol = ColumnIndex(headers, amountHeader);
        var remainingCol = ColumnIndex(headers, remainingHeader);
        if (amountCol >= 0) amountCols.Add(amountCol);
        if (remainingCol >= 0 && remainingCol != amountCol) amountCols.Add(remainingCol);

        var schedule = BuildScheduleLookup(sheet, side);
        var updated = 0;
        for (var r = 1; r < table.Count; r++)
        {
            var row = table[r];
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            if (invoiceCol < 0 || invoiceCol >= row.Count) continue;
            var inv = row[invoiceCol].Trim();
            if (string.IsNullOrWhiteSpace(inv)) continue;
            if (!TryMatchSchedule(schedule, inv, out var due, out var amount)) continue;

            var amountText = amount.ToString("0.00", CultureInfo.InvariantCulture);
            var dueText = due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (dueCol >= 0)
                SetCell(row, dueCol, dueText);
            foreach (var col in amountCols)
                SetCell(row, col, amountText);
            updated++;
        }

        var sb = new StringBuilder();
        if (hadBom) sb.Append('\uFEFF');
        for (var r = 0; r < table.Count; r++)
        {
            if (r > 0) sb.Append(newline);
            sb.Append(string.Join(delimiter, table[r].Select(cell => EscapeCsv(cell, delimiter))));
        }

        if (text.EndsWith('\n') || text.EndsWith('\r'))
            sb.Append(newline);

        return (Encoding.UTF8.GetBytes(sb.ToString()), updated);
    }

    private static int ColumnIndex(List<string> headers, string? header) =>
        header is null ? -1 : headers.FindIndex(h => string.Equals(h, header, StringComparison.OrdinalIgnoreCase));

    private static void SetCell(List<string> row, int col, string value)
    {
        while (row.Count <= col) row.Add("");
        row[col] = value;
    }

    private static char DetectDelimiter(string text)
    {
        var comma = 0;
        var semi = 0;
        var tab = 0;
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                {
                    i++;
                    continue;
                }
                inQuotes = !inQuotes;
                continue;
            }

            if (inQuotes) continue;
            if (c is '\n' or '\r') break;
            if (c == ',') comma++;
            else if (c == ';') semi++;
            else if (c == '\t') tab++;
        }

        if (tab > 0 && tab >= comma && tab >= semi) return '\t';
        if (semi > comma) return ';';
        return ',';
    }

    private static List<List<string>> ParseTable(string text, char delimiter)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else inQuotes = !inQuotes;
            }
            else if (c == delimiter && !inQuotes)
            {
                row.Add(cell.ToString());
                cell.Clear();
            }
            else if ((c == '\n' || c == '\r') && !inQuotes)
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString());
                cell.Clear();
                rows.Add(row);
                row = [];
            }
            else cell.Append(c);
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        if (rows.Count > 0 && rows[^1].All(string.IsNullOrEmpty)
            && (text.EndsWith('\n') || text.EndsWith('\r')))
            rows.RemoveAt(rows.Count - 1);

        return rows;
    }

    private static string EscapeCsv(string value, char delimiter)
    {
        if (value.Contains(delimiter) || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        return value;
    }

    private static Dictionary<string, (DateOnly Due, decimal Amount)> BuildScheduleLookup(
        ForecastSheetDto sheet,
        PaymentCsvSide side = PaymentCsvSide.Both)
    {
        var weekEnds = sheet.Weeks.ToDictionary(w => w.Week, w => w.PeriodEnd);
        var map = new Dictionary<string, (DateOnly Due, decimal Amount)>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in sheet.Rows)
        {
            if (row.InvoiceNumber is "HIST-AR" or "HIST-AP"
                || row.PartyName.Contains("Historical", StringComparison.OrdinalIgnoreCase))
                continue;
            if (side == PaymentCsvSide.Ar && row.Flow != ForecastFlow.Inflow) continue;
            if (side == PaymentCsvSide.Ap && row.Flow != ForecastFlow.Outflow) continue;

            var cells = row.Cells
                .Where(c => c.EffectiveAmount > 0 && weekEnds.ContainsKey(c.Week))
                .OrderBy(c => c.IsPrediction ? 1 : 0)
                .ThenByDescending(c => c.EffectiveAmount)
                .ToList();
            if (cells.Count == 0) continue;

            var cell = cells[0];
            var due = weekEnds[cell.Week];
            var amount = Math.Round(cell.EffectiveAmount, 2);
            if (row.InvoiceNumber is "PAYROLL" or "RENT")
            {
                amount = Math.Round(
                    row.Cells.Where(c => !c.IsPrediction && c.EffectiveAmount > 0).Sum(c => c.EffectiveAmount), 2);
                if (amount <= 0) amount = Math.Round(row.Cells.Sum(c => c.EffectiveAmount), 2);
            }

            void Remember(string raw)
            {
                var key = NormalizeKey(raw);
                if (key.Length > 0) map[key] = (due, amount);
            }

            Remember(row.InvoiceNumber);
            if (row.SourceId is { } sid)
            {
                Remember(sid.ToString("N"));
                Remember(sid.ToString("D"));
            }
        }

        return map;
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
        if (key.Length == 0) return false;
        if (schedule.TryGetValue(key, out var hit))
        {
            due = hit.Due;
            amount = hit.Amount;
            return true;
        }

        foreach (var (k, v) in schedule)
        {
            if (k.Length < 4 || key.Length < 4) continue;
            if (key.EndsWith(k, StringComparison.OrdinalIgnoreCase)
                || k.EndsWith(key, StringComparison.OrdinalIgnoreCase)
                || (k.Length >= 6 && key.Length >= 6
                    && (key.Contains(k, StringComparison.OrdinalIgnoreCase)
                        || k.Contains(key, StringComparison.OrdinalIgnoreCase))))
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

    private static (List<Dictionary<string, string>> Ar, List<Dictionary<string, string>> Ap) ResolveSides(
        List<Dictionary<string, string>> rows, PaymentCsvSide side) =>
        side switch
        {
            PaymentCsvSide.Ar => (rows, []),
            PaymentCsvSide.Ap => ([], rows),
            _ => Classify(rows)
        };

    private static (List<Dictionary<string, string>> Ar, List<Dictionary<string, string>> Ap) Classify(
        List<Dictionary<string, string>> rows)
    {
        var ar = new List<Dictionary<string, string>>();
        var ap = new List<Dictionary<string, string>>();
        foreach (var row in rows)
        {
            if (IsApPaymentMethod(GetCanon(row, "PaymentMethod")))
                ap.Add(row);
            else
                ar.Add(row);
        }
        return (ar, ap);
    }

    private static bool IsApPaymentMethod(string? method)
    {
        if (string.IsNullOrWhiteSpace(method)) return false;
        var m = method.Trim().ToLowerInvariant();
        return m.Contains("wire")
               || m.Contains("third part")
               || m.Contains("third-party")
               || m.Contains("regulatory");
    }

    private static Dictionary<string, string?> BuildColumnMap(
        IEnumerable<string> headers,
        IReadOnlyDictionary<string, string>? columnMap = null)
    {
        var headerList = headers.ToList();
        var normalized = headerList
            .Select(h => (Raw: h, Norm: Normalize(h)))
            .Where(h => !string.IsNullOrEmpty(h.Norm))
            .ToList();

        var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Longer / more specific aliases first so "invoicedate" doesn't steal InvoiceNumber.
        foreach (var (field, aliases) in FieldAliases)
        {
            string? hit = null;
            foreach (var alias in aliases.OrderByDescending(a => a.Length))
            {
                var exact = normalized.FirstOrDefault(h =>
                    !used.Contains(h.Raw) && h.Norm == alias);
                if (exact.Raw is not null)
                {
                    hit = exact.Raw;
                    break;
                }
            }

            if (hit is null)
            {
                var dateField = field is "InvoiceDate" or "DueDate" or "ClearingDate";
                foreach (var alias in aliases.Where(a => a.Length >= 5).OrderByDescending(a => a.Length))
                {
                    // Allow Vendor_Invoice_No ← invoiceno, but never bind Invoice_Date to InvoiceNumber.
                    var candidate = normalized.FirstOrDefault(h =>
                        !used.Contains(h.Raw)
                        && h.Norm.Length >= alias.Length
                        && (h.Norm.EndsWith(alias, StringComparison.Ordinal)
                            || h.Norm.StartsWith(alias, StringComparison.Ordinal))
                        && (dateField || !LooksLikeDateHeader(h.Norm)));
                    if (candidate.Raw is not null)
                    {
                        hit = candidate.Raw;
                        break;
                    }
                }
            }

            map[field] = hit;
            if (hit is not null) used.Add(hit);
        }

        if (columnMap is not null)
        {
            foreach (var (target, sourceHeader) in columnMap)
            {
                if (string.IsNullOrWhiteSpace(target) || !FieldAliases.ContainsKey(target))
                    continue;

                if (string.IsNullOrWhiteSpace(sourceHeader))
                {
                    if (map.TryGetValue(target, out var prev) && prev is not null)
                        used.Remove(prev);
                    map[target] = null;
                    continue;
                }

                var match = headerList.FirstOrDefault(h =>
                    string.Equals(h, sourceHeader, StringComparison.OrdinalIgnoreCase)
                    || Normalize(h) == Normalize(sourceHeader));
                if (match is null) continue;

                if (map.TryGetValue(target, out var old) && old is not null)
                    used.Remove(old);

                foreach (var key in map.Keys
                             .Where(k =>
                                 string.Equals(map[k], match, StringComparison.OrdinalIgnoreCase)
                                 && !string.Equals(k, target, StringComparison.OrdinalIgnoreCase))
                             .ToList())
                {
                    map[key] = null;
                }

                map[target] = match;
                used.Add(match);
            }
        }

        return map;
    }

    private static bool LooksLikeDateHeader(string norm) =>
        norm.Contains("date", StringComparison.Ordinal)
        || norm.EndsWith("dt", StringComparison.Ordinal);

    private static bool HasMinimumColumns(Dictionary<string, string?> map)
    {
        // Amount is required; invoice# or party+date is enough to build rows.
        if (map.GetValueOrDefault("Amount") is null && map.GetValueOrDefault("RemainingAmount") is null)
            return false;
        return map.GetValueOrDefault("InvoiceNumber") is not null
               || map.GetValueOrDefault("PartyId") is not null
               || map.GetValueOrDefault("PartyName") is not null;
    }

    private static List<Dictionary<string, string>> NormalizeRows(
        List<Dictionary<string, string>> rawRows, Dictionary<string, string?> map)
    {
        var result = new List<Dictionary<string, string>>(rawRows.Count);
        var i = 0;
        foreach (var raw in rawRows)
        {
            i++;
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (field, header) in map)
            {
                if (header is null) continue;
                if (raw.TryGetValue(header, out var v) && !string.IsNullOrWhiteSpace(v))
                    row[field] = v.Trim();
            }

            // Synthesize missing invoice number so sparse AP/AR exports still load.
            if (!row.ContainsKey("InvoiceNumber"))
            {
                var party = row.GetValueOrDefault("PartyId")
                            ?? row.GetValueOrDefault("PartyName")
                            ?? "ROW";
                row["InvoiceNumber"] = $"{party}-{i}";
            }

            if (!row.ContainsKey("Amount") && row.TryGetValue("RemainingAmount", out var rem))
                row["Amount"] = rem;

            if (!row.ContainsKey("RemainingAmount") && row.TryGetValue("Amount", out var amt))
                row["RemainingAmount"] = amt;

            if (!row.ContainsKey("PartyId"))
                row["PartyId"] = row.GetValueOrDefault("PartyName") ?? "UNKNOWN";

            if (!row.ContainsKey("PartyName"))
                row["PartyName"] = row["PartyId"];

            result.Add(row);
        }
        return result;
    }

    private static List<BcSalesInvoice> MapToSalesInvoices(
        List<Dictionary<string, string>> rows, DateOnly asOf, int take)
    {
        var parsed = new List<(BcSalesInvoice Inv, decimal Amount, DateOnly Due)>();
        foreach (var row in rows)
        {
            var docNo = GetCanon(row, "InvoiceNumber");
            if (string.IsNullOrWhiteSpace(docNo)) continue;
            var amount = ParseDecimal(GetCanon(row, "RemainingAmount") ?? GetCanon(row, "Amount"));
            if (amount <= 0) continue;

            var docDate = ParseDate(GetCanon(row, "InvoiceDate"));
            var dueDate = ParseDate(GetCanon(row, "DueDate") ?? GetCanon(row, "InvoiceDate"));
            var cust = GetCanon(row, "PartyId") ?? "UNKNOWN";
            var name = GetCanon(row, "PartyName") ?? cust;
            var payMethod = GetCanon(row, "PaymentMethod") ?? "";

            parsed.Add((new BcSalesInvoice
            {
                ExternalId = $"CSV-AR-{docNo}",
                InvoiceNumber = docNo,
                CustomerExternalId = cust,
                CustomerName = name,
                InvoiceDate = docDate,
                DueDate = dueDate,
                Amount = ParseDecimal(GetCanon(row, "Amount")) is var gross && gross > 0 ? gross : amount,
                RemainingAmount = amount,
                SourcePayloadJson = JsonSerializer.Serialize(new
                {
                    source = "PaymentHistoryCsv",
                    side = "AR",
                    paymentMethod = payMethod,
                    clearingDate = GetCanon(row, "ClearingDate"),
                    paymentTerm = GetCanon(row, "PaymentTerm")
                }, JsonOptions)
            }, amount, dueDate));
        }

        // Prefer most recent due dates (recent open work), not largest historical amounts.
        return Rebase(parsed.OrderByDescending(x => x.Due).ThenByDescending(x => x.Amount).Take(take).ToList(), asOf)
            .Select(x => x.Inv).ToList();
    }

    private static List<BcPurchaseInvoice> MapToPurchaseInvoices(
        List<Dictionary<string, string>> rows, DateOnly asOf, int take)
    {
        var parsed = new List<(BcPurchaseInvoice Inv, decimal Amount, DateOnly Due)>();
        foreach (var row in rows)
        {
            var docNo = GetCanon(row, "InvoiceNumber");
            if (string.IsNullOrWhiteSpace(docNo)) continue;
            var amount = ParseDecimal(GetCanon(row, "RemainingAmount") ?? GetCanon(row, "Amount"));
            if (amount <= 0) continue;

            var docDate = ParseDate(GetCanon(row, "InvoiceDate"));
            var dueDate = ParseDate(GetCanon(row, "DueDate") ?? GetCanon(row, "InvoiceDate"));
            var party = GetCanon(row, "PartyId") ?? "UNKNOWN";
            var name = GetCanon(row, "PartyName") ?? party;
            var payMethod = GetCanon(row, "PaymentMethod") ?? "AP";

            parsed.Add((new BcPurchaseInvoice
            {
                ExternalId = $"CSV-AP-{docNo}",
                InvoiceNumber = docNo,
                VendorExternalId = party.StartsWith("V-", StringComparison.OrdinalIgnoreCase) ? party : $"V-{party}",
                VendorName = string.IsNullOrWhiteSpace(payMethod) || payMethod == "AP"
                    ? name
                    : $"{name} ({payMethod.Trim()})",
                InvoiceDate = docDate,
                DueDate = dueDate,
                Amount = ParseDecimal(GetCanon(row, "Amount")) is var gross && gross > 0 ? gross : amount,
                RemainingAmount = amount,
                SourcePayloadJson = JsonSerializer.Serialize(new
                {
                    source = "PaymentHistoryCsv",
                    side = "AP",
                    paymentMethod = payMethod,
                    clearingDate = GetCanon(row, "ClearingDate"),
                    paymentTerm = GetCanon(row, "PaymentTerm")
                }, JsonOptions)
            }, amount, dueDate));
        }

        return Rebase(parsed.OrderByDescending(x => x.Due).ThenByDescending(x => x.Amount).Take(take).ToList(), asOf)
            .Select(x => x.Inv).ToList();
    }

    private static List<(T Inv, decimal Amount, DateOnly Due)> Rebase<T>(
        List<(T Inv, decimal Amount, DateOnly Due)> selected, DateOnly asOf)
        where T : class
    {
        if (selected.Count == 0) return selected;

        var maxDue = selected.Max(x => x.Due.DayNumber);
        var targetMax = asOf.AddDays(14).DayNumber;
        var shift = targetMax - maxDue;

        foreach (var item in selected)
        {
            if (item.Inv is BcSalesInvoice s)
            {
                s.InvoiceDate = s.InvoiceDate.AddDays(shift);
                s.DueDate = ClampDue(s.DueDate.AddDays(shift), asOf);
            }
            else if (item.Inv is BcPurchaseInvoice p)
            {
                p.InvoiceDate = p.InvoiceDate.AddDays(shift);
                p.DueDate = ClampDue(p.DueDate.AddDays(shift), asOf);
            }
        }

        return selected;
    }

    private static DateOnly ClampDue(DateOnly due, DateOnly asOf)
    {
        if (due < asOf) return asOf.AddDays(7);
        if (due > asOf.AddDays(13 * 7)) return asOf.AddDays(13 * 7);
        return due;
    }

    private static List<Dictionary<string, string>> ReadRows(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var headerLine = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(headerLine)) return [];

        var rawHeaders = SplitCsvLine(headerLine);
        var headers = DeduplicateHeaders(rawHeaders);
        var rows = new List<Dictionary<string, string>>();
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cells = SplitCsvLine(line);
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
            {
                var key = headers[i];
                if (string.IsNullOrEmpty(key)) continue;
                dict[key] = i < cells.Count ? cells[i].Trim() : "";
            }
            rows.Add(dict);
        }
        return rows;
    }

    private static List<string> DeduplicateHeaders(List<string> headers)
    {
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>(headers.Count);
        foreach (var raw in headers)
        {
            var key = raw.Trim().TrimStart('\uFEFF');
            if (string.IsNullOrEmpty(key))
            {
                result.Add(key);
                continue;
            }
            if (seen.TryGetValue(key, out var n))
            {
                seen[key] = n + 1;
                result.Add($"{key}_{n + 1}");
            }
            else
            {
                seen[key] = 1;
                result.Add(key);
            }
        }
        return result;
    }

    private static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else inQuotes = !inQuotes;
            }
            else if ((c == ',' || c == ';' || c == '\t') && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else sb.Append(c);
        }
        result.Add(sb.ToString());
        return result;
    }

    private static string? GetCanon(IReadOnlyDictionary<string, string> row, string field) =>
        row.TryGetValue(field, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;

    private static string Normalize(string s) =>
        new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static DateOnly ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return DateOnly.FromDateTime(DateTime.UtcNow.Date);
        if (DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return d;
        if (DateOnly.TryParse(value, CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out d))
            return d;
        if (DateOnly.TryParse(value, CultureInfo.GetCultureInfo("en-AU"), DateTimeStyles.None, out d))
            return d;
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return DateOnly.FromDateTime(dt);
        if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out dt))
            return DateOnly.FromDateTime(dt);
        return DateOnly.FromDateTime(DateTime.UtcNow.Date);
    }

    private static decimal ParseDecimal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0m;
        var cleaned = value.Replace("$", "").Replace("£", "").Replace("€", "").Replace(",", "").Trim();
        return decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0m;
    }
}
