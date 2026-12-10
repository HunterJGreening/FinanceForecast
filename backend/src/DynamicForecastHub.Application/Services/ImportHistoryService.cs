using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class ImportHistoryService(IAppDbContext db) : IImportHistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<ImportHistorySummaryDto>> ListAsync(
        CancellationToken cancellationToken = default)
    {
        var batches = await db.ImportBatches.AsNoTracking()
            .OrderByDescending(b => b.StartedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        return batches.Select(ToSummary).ToList();
    }

    public async Task<ImportHistoryDetailDto?> GetAsync(
        Guid batchId, CancellationToken cancellationToken = default)
    {
        var batch = await db.ImportBatches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == batchId, cancellationToken);
        if (batch is null) return null;

        var summary = ToSummary(batch);
        var (weekTotals, _) = ParseSnapshot(batch.CashflowSnapshotJson);

        // Archived open items are filtered out of live sets — use IgnoreQueryFilters via raw counts on batch id.
        var arCount = await db.ArOpenItems.IgnoreQueryFilters()
            .CountAsync(x => x.ImportBatchId == batchId && x.OwnerUserId == batch.OwnerUserId, cancellationToken);
        var apCount = await db.ApOpenItems.IgnoreQueryFilters()
            .CountAsync(x => x.ImportBatchId == batchId && x.OwnerUserId == batch.OwnerUserId, cancellationToken);

        // Live filter still applies when OwnerUserId matches design-time empty — prefer batch counts when zero.
        if (arCount == 0) arCount = batch.SalesInvoiceCount;
        if (apCount == 0) apCount = batch.PurchaseInvoiceCount;

        return new ImportHistoryDetailDto(
            summary.BatchId,
            summary.StartedAt,
            summary.CompletedAt,
            summary.ArchivedAt,
            summary.Source,
            summary.FileName,
            summary.Status,
            summary.SalesInvoiceCount,
            summary.PurchaseInvoiceCount,
            summary.OpeningCash,
            summary.ClosingCash,
            summary.NetCash,
            summary.HasSnapshot,
            batch.Message,
            arCount,
            apCount,
            weekTotals);
    }

    private static ImportHistorySummaryDto ToSummary(ImportBatch batch)
    {
        var (_, opening, closing, net) = ParseSnapshotFull(batch.CashflowSnapshotJson);
        return new ImportHistorySummaryDto(
            batch.Id,
            batch.StartedAt,
            batch.CompletedAt,
            batch.ArchivedAt,
            batch.Source,
            batch.FileName,
            batch.Status,
            batch.SalesInvoiceCount,
            batch.PurchaseInvoiceCount,
            opening,
            closing,
            net,
            !string.IsNullOrWhiteSpace(batch.CashflowSnapshotJson));
    }

    private static (IReadOnlyDictionary<string, decimal> Weeks, bool _) ParseSnapshot(string? json)
    {
        var (weeks, _, _, _) = ParseSnapshotFull(json);
        return (weeks, true);
    }

    private static (
        IReadOnlyDictionary<string, decimal> Weeks,
        decimal? Opening,
        decimal? Closing,
        decimal? Net) ParseSnapshotFull(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (new Dictionary<string, decimal>(), null, null, null);

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            decimal? opening = root.TryGetProperty("openingCash", out var o) && o.ValueKind == JsonValueKind.Number
                ? o.GetDecimal()
                : null;
            decimal? closing = root.TryGetProperty("closingCash", out var c) && c.ValueKind == JsonValueKind.Number
                ? c.GetDecimal()
                : null;
            decimal? net = root.TryGetProperty("netCash", out var n) && n.ValueKind == JsonValueKind.Number
                ? n.GetDecimal()
                : null;

            var weeks = new Dictionary<string, decimal>();
            if (root.TryGetProperty("weekTotals", out var wt) && wt.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in wt.EnumerateArray())
                {
                    if (!item.TryGetProperty("week", out var w)) continue;
                    var week = w.GetInt32();
                    var weekNet = item.TryGetProperty("net", out var wn) && wn.ValueKind == JsonValueKind.Number
                        ? wn.GetDecimal()
                        : 0m;
                    weeks[$"W{week}"] = weekNet;
                }
            }

            return (weeks, opening, closing, net);
        }
        catch (JsonException)
        {
            return (new Dictionary<string, decimal>(), null, null, null);
        }
    }
}
