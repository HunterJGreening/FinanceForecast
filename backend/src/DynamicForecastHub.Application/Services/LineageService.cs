using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class LineageService(IAppDbContext db) : ILineageService
{
    public async Task<LineagePathDto?> GetPathAsync(string entityType, Guid id, CancellationToken cancellationToken = default)
    {
        var nodes = new List<LineageNodeDto>();
        var visited = new HashSet<string>();
        var currentType = Normalize(entityType);
        var currentId = id;

        while (!string.IsNullOrEmpty(currentType) && visited.Add($"{currentType}:{currentId}"))
        {
            var node = await ResolveNodeAsync(currentType, currentId, cancellationToken);
            if (node is null) break;
            nodes.Add(node);
            if (node.ParentEntityType is null || node.ParentEntityId is null) break;
            currentType = Normalize(node.ParentEntityType);
            currentId = node.ParentEntityId.Value;
        }

        if (nodes.Count == 0) return null;
        nodes.Reverse();
        return new LineagePathDto(Normalize(entityType), id, nodes);
    }

    private async Task<LineageNodeDto?> ResolveNodeAsync(string entityType, Guid id, CancellationToken ct)
    {
        switch (Normalize(entityType))
        {
            case "ForecastAdjustment":
            {
                var a = await db.ForecastAdjustments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return a is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.ForecastAdjustment), a.Id,
                    $"Adjustment by {a.AdjustedBy}", a.Reason, a.NewAmount,
                    nameof(LineageEntityType.ForecastLine), a.SourceId);
            }
            case "ForecastLine":
            {
                var l = await db.ForecastLines.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return l is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.ForecastLine), l.Id,
                    $"{l.Category} {l.Scenario} @ {l.HorizonDays}d", l.Explanation, l.Amount,
                    l.SourceType, l.SourceId);
            }
            case "ArOpenItem":
            {
                var i = await db.ArOpenItems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return i is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.ArOpenItem), i.Id,
                    $"AR {i.InvoiceNumber}", i.CustomerName, i.RemainingAmount,
                    i.SourceType, i.SourceId);
            }
            case "ApOpenItem":
            {
                var i = await db.ApOpenItems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return i is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.ApOpenItem), i.Id,
                    $"AP {i.InvoiceNumber}", i.VendorName, i.RemainingAmount,
                    i.SourceType, i.SourceId);
            }
            case "ValidationResult":
            {
                var v = await db.ValidationResults.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return v is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.ValidationResult), v.Id,
                    $"{v.Status} / {v.RuleCode}", v.Message, null,
                    v.SourceType, v.SourceId);
            }
            case "BcSalesInvoice":
            {
                var s = await db.BcSalesInvoices.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return s is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.BcSalesInvoice), s.Id,
                    $"BC Sales {s.InvoiceNumber}", s.CustomerName, s.RemainingAmount,
                    nameof(LineageEntityType.ImportBatch), s.ImportBatchId);
            }
            case "BcPurchaseInvoice":
            {
                var p = await db.BcPurchaseInvoices.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return p is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.BcPurchaseInvoice), p.Id,
                    $"BC Purchase {p.InvoiceNumber}", p.VendorName, p.RemainingAmount,
                    nameof(LineageEntityType.ImportBatch), p.ImportBatchId);
            }
            case "BcGlEntry":
            {
                var g = await db.BcGlEntries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return g is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.BcGlEntry), g.Id,
                    $"GL {g.AccountCode}", g.AccountName, g.Amount,
                    nameof(LineageEntityType.ImportBatch), g.ImportBatchId);
            }
            case "ImportBatch":
            {
                var b = await db.ImportBatches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                return b is null ? null : new LineageNodeDto(
                    nameof(LineageEntityType.ImportBatch), b.Id,
                    $"Import {b.Status}", b.Source, null, null, null);
            }
            default:
                return null;
        }
    }

    private static string Normalize(string entityType)
    {
        if (string.IsNullOrWhiteSpace(entityType)) return entityType;
        return entityType.Trim() switch
        {
            var s when s.Equals("forecastadjustment", StringComparison.OrdinalIgnoreCase) => "ForecastAdjustment",
            var s when s.Equals("forecastline", StringComparison.OrdinalIgnoreCase) => "ForecastLine",
            var s when s.Equals("aropenitem", StringComparison.OrdinalIgnoreCase) => "ArOpenItem",
            var s when s.Equals("apopenitem", StringComparison.OrdinalIgnoreCase) => "ApOpenItem",
            var s when s.Equals("validationresult", StringComparison.OrdinalIgnoreCase) => "ValidationResult",
            var s when s.Equals("bcsalesinvoice", StringComparison.OrdinalIgnoreCase) => "BcSalesInvoice",
            var s when s.Equals("bcpurchaseinvoice", StringComparison.OrdinalIgnoreCase) => "BcPurchaseInvoice",
            var s when s.Equals("bcglentry", StringComparison.OrdinalIgnoreCase) => "BcGlEntry",
            var s when s.Equals("importbatch", StringComparison.OrdinalIgnoreCase) => "ImportBatch",
            _ => entityType
        };
    }
}
