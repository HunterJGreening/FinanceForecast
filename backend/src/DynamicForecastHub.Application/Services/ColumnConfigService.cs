using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class ColumnConfigService(IAppDbContext db, IAuditService audit) : IColumnConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly IReadOnlyList<ColumnConfigColumnDto> DefaultAr =
    [
        Col("externalId", "ExternalId", "External Id", 0),
        Col("invoiceNumber", "InvoiceNumber", "Invoice #", 1),
        Col("customerExternalId", "CustomerExternalId", "Customer Id", 2),
        Col("customerName", "CustomerName", "Customer", 3),
        Col("invoiceDate", "InvoiceDate", "Invoice Date", 4),
        Col("dueDate", "DueDate", "Due Date", 5),
        Col("amount", "Amount", "Amount", 6),
        Col("remainingAmount", "RemainingAmount", "Outstanding", 7),
        Col("currency", "Currency", "Currency", 8),
        Col("country", "Country", "Country", 9),
    ];

    private static readonly IReadOnlyList<ColumnConfigColumnDto> DefaultAp =
    [
        Col("externalId", "ExternalId", "External Id", 0),
        Col("invoiceNumber", "InvoiceNumber", "Bill #", 1),
        Col("vendorExternalId", "VendorExternalId", "Vendor Id", 2),
        Col("vendorName", "VendorName", "Supplier", 3),
        Col("invoiceDate", "InvoiceDate", "Bill Date", 4),
        Col("dueDate", "DueDate", "Due Date", 5),
        Col("amount", "Amount", "Amount", 6),
        Col("remainingAmount", "RemainingAmount", "Outstanding", 7),
        Col("currency", "Currency", "Currency", 8),
        Col("country", "Country", "Country", 9),
    ];

    /// <summary>Bank Transactions grid + Bank Extract CSV header map.</summary>
    private static readonly IReadOnlyList<ColumnConfigColumnDto> DefaultBank =
    [
        Col("date", "Date", "Date", 0),
        Col("description", "Description", "Description", 1),
        Col("amount", "Amount", "Amount (AUD, +in / -out)", 2),
        Col("reference", "Reference", "Reference", 3),
        Col("categoryOverride", "CategoryOverride", "Category override", 4),
        Col("ruleRow", "RuleRow", "Rule row", 5),
        Col("finalCategory", "FinalCategory", "Final category", 6),
        Col("weekNumber", "WeekNumber", "Week #", 7),
        Col("source", "Source", "Source", 8),
        Col("flags", "Flags", "Flags", 9),
        Col("account", "Account", "Account", 10),
        Col("currency", "Currency", "Currency", 11),
        Col("originalAmount", "OriginalAmount", "Original amount (+in / -out)", 12),
        Col("fxRateToAud", "FxRateToAud", "FX rate to AUD", 13),
        Col("extractRow", "ExtractRow", "Extract row", 14),
        // Extract CSV source-field aliases (used when mapping file headers)
        Col("narrative", "Narrative", "Narrative", 15),
        Col("absoluteAmount", "AbsoluteAmount", "AbsoluteAmount", 16),
        Col("transactionIndicator", "TransactionIndicator", "CR|DR", 17),
        Col("fxRate", "FxRate", "FxRate", 18),
    ];

    public async Task<ColumnConfigSheetDto> GetAsync(string side, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(side);
        var key = Key(normalized);
        var row = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (row is null || string.IsNullOrWhiteSpace(row.Value))
            return new ColumnConfigSheetDto(normalized, Defaults(normalized));

        try
        {
            var cols = JsonSerializer.Deserialize<List<ColumnConfigColumnDto>>(row.Value, JsonOptions);
            if (cols is null || cols.Count == 0)
                return new ColumnConfigSheetDto(normalized, Defaults(normalized));
            return new ColumnConfigSheetDto(normalized, cols.OrderBy(c => c.SortOrder).ToList());
        }
        catch
        {
            return new ColumnConfigSheetDto(normalized, Defaults(normalized));
        }
    }

    public async Task<ColumnConfigSheetDto> SaveAsync(
        string side, SaveColumnConfigRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(side);
        var key = Key(normalized);
        var columns = (request.Columns ?? [])
            .Select((c, i) => c with
            {
                Id = string.IsNullOrWhiteSpace(c.Id) ? Guid.NewGuid().ToString("N") : c.Id,
                SortOrder = c.SortOrder >= 0 ? c.SortOrder : i,
                TargetField = c.TargetField.Trim(),
                DisplayName = string.IsNullOrWhiteSpace(c.DisplayName) ? c.TargetField : c.DisplayName.Trim(),
            })
            .OrderBy(c => c.SortOrder)
            .ToList();

        var row = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (row is null)
        {
            row = new AppSetting { Key = key };
            db.AppSettings.Add(row);
        }

        row.Value = JsonSerializer.Serialize(columns, JsonOptions);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ColumnConfig.Save", "AppSetting", row.Id,
            new { Side = normalized, Count = columns.Count }, cancellationToken);
        return new ColumnConfigSheetDto(normalized, columns);
    }

    private static string Normalize(string side)
    {
        var s = side.Trim().ToLowerInvariant();
        return s switch
        {
            "ap" => "ap",
            "bank" => "bank",
            _ => "ar",
        };
    }

    private static string Key(string side) => $"column_config.{side}";

    private static IReadOnlyList<ColumnConfigColumnDto> Defaults(string side) =>
        side switch
        {
            "ap" => DefaultAp,
            "bank" => DefaultBank,
            _ => DefaultAr,
        };

    private static ColumnConfigColumnDto Col(string id, string target, string display, int order) =>
        new(id, target, display, null, true, order);
}
