using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Infrastructure.Bc;

public sealed class OpenItemImportWriter(AppDbContext db, IAuditService audit) : IOpenItemImportWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ImportBatch> BeginBatchAsync(
        string source, string? fileName = null, CancellationToken cancellationToken = default)
    {
        var batch = new ImportBatch
        {
            Status = "Running",
            StartedAt = DateTimeOffset.UtcNow,
            Source = source,
            FileName = string.IsNullOrWhiteSpace(fileName) ? null : fileName.Trim()
        };
        db.ImportBatches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);
        return batch;
    }

    public async Task CompleteBatchAsync(
        ImportBatch batch, string actor, string message, CancellationToken cancellationToken = default)
    {
        batch.Status = "Completed";
        batch.CompletedAt = DateTimeOffset.UtcNow;
        batch.Message = message;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Import.Run", nameof(ImportBatch), batch.Id, new
        {
            batch.Source,
            batch.CustomerCount,
            batch.VendorCount,
            batch.SalesInvoiceCount,
            batch.PurchaseInvoiceCount,
            batch.GlEntryCount
        }, cancellationToken);
    }

    public async Task FailBatchAsync(ImportBatch batch, string message, CancellationToken cancellationToken = default)
    {
        batch.Status = "Failed";
        batch.CompletedAt = DateTimeOffset.UtcNow;
        batch.Message = message;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearOperationalDatasetAsync(CancellationToken cancellationToken = default)
    {
        await ArchiveLiveDatasetAsync(archiveAr: true, archiveAp: true, archivePartiesAndGl: true, cancellationToken);
    }

    public async Task ReplaceHistoricalWeekStatsAsync(
        IEnumerable<HistoricalWeekStat> stats, CancellationToken cancellationToken = default)
    {
        db.HistoricalWeekStats.RemoveRange(db.HistoricalWeekStats);
        await db.SaveChangesAsync(cancellationToken);
        db.HistoricalWeekStats.AddRange(stats);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearArDatasetAsync(CancellationToken cancellationToken = default)
    {
        await ArchiveLiveDatasetAsync(archiveAr: true, archiveAp: false, archivePartiesAndGl: false, cancellationToken);
    }

    public async Task ClearApDatasetAsync(CancellationToken cancellationToken = default)
    {
        await ArchiveLiveDatasetAsync(archiveAr: false, archiveAp: true, archivePartiesAndGl: false, cancellationToken);
    }

    private async Task ArchiveLiveDatasetAsync(
        bool archiveAr,
        bool archiveAp,
        bool archivePartiesAndGl,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var snapshotJson = await BuildCashflowSnapshotJsonAsync(cancellationToken);

        var batchIds = new HashSet<Guid>();
        if (archiveAr)
        {
            foreach (var id in await db.ArOpenItems.Where(x => x.ImportBatchId != null)
                         .Select(x => x.ImportBatchId!.Value).Distinct().ToListAsync(cancellationToken))
                batchIds.Add(id);
            foreach (var id in await db.BcSalesInvoices.Where(x => x.ImportBatchId != null)
                         .Select(x => x.ImportBatchId!.Value).Distinct().ToListAsync(cancellationToken))
                batchIds.Add(id);
        }

        if (archiveAp)
        {
            foreach (var id in await db.ApOpenItems.Where(x => x.ImportBatchId != null)
                         .Select(x => x.ImportBatchId!.Value).Distinct().ToListAsync(cancellationToken))
                batchIds.Add(id);
            foreach (var id in await db.BcPurchaseInvoices.Where(x => x.ImportBatchId != null)
                         .Select(x => x.ImportBatchId!.Value).Distinct().ToListAsync(cancellationToken))
                batchIds.Add(id);
        }

        if (batchIds.Count > 0)
        {
            var batches = await db.ImportBatches
                .Where(b => batchIds.Contains(b.Id) && b.ArchivedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var batch in batches)
            {
                batch.ArchivedAt = now;
                if (string.IsNullOrWhiteSpace(batch.CashflowSnapshotJson))
                    batch.CashflowSnapshotJson = snapshotJson;
            }
        }

        if (archiveAr)
        {
            foreach (var row in await db.ArOpenItems.ToListAsync(cancellationToken))
                row.IsLive = false;
            foreach (var row in await db.BcSalesInvoices.ToListAsync(cancellationToken))
                row.IsLive = false;
        }

        if (archiveAp)
        {
            foreach (var row in await db.ApOpenItems.ToListAsync(cancellationToken))
                row.IsLive = false;
            foreach (var row in await db.BcPurchaseInvoices.ToListAsync(cancellationToken))
                row.IsLive = false;
        }

        if (archivePartiesAndGl)
        {
            foreach (var row in await db.BcCustomers.ToListAsync(cancellationToken))
                row.IsLive = false;
            foreach (var row in await db.BcVendors.ToListAsync(cancellationToken))
                row.IsLive = false;
            foreach (var row in await db.BcGlEntries.ToListAsync(cancellationToken))
                row.IsLive = false;
            db.HistoricalWeekStats.RemoveRange(db.HistoricalWeekStats);
        }

        // Forecasts always rebuild after import — archive live runs so history keeps prior lines.
        foreach (var run in await db.ForecastRuns.ToListAsync(cancellationToken))
            run.IsLive = false;

        if (await db.ValidationResults.AnyAsync(cancellationToken))
            db.ValidationResults.RemoveRange(db.ValidationResults);

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> BuildCashflowSnapshotJsonAsync(CancellationToken cancellationToken)
    {
        var run = await db.ForecastRuns.AsNoTracking()
            .Include(r => r.Lines)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (run is null)
        {
            return JsonSerializer.Serialize(new
            {
                openingCash = (decimal?)null,
                closingCash = (decimal?)null,
                netCash = (decimal?)null,
                weekTotals = Array.Empty<object>(),
                capturedAt = DateTimeOffset.UtcNow
            }, JsonOptions);
        }

        var weekTotals = run.Lines
            .GroupBy(l => l.WeekNumber)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var inflow = g.Where(l => l.Flow == ForecastFlow.Inflow).Sum(l => l.Amount);
                var outflow = g.Where(l => l.Flow == ForecastFlow.Outflow).Sum(l => l.Amount);
                return new
                {
                    week = g.Key,
                    inflow,
                    outflow,
                    net = inflow - outflow
                };
            })
            .ToList();

        var net = weekTotals.Sum(w => w.net);
        var closing = run.OpeningCash + net;
        return JsonSerializer.Serialize(new
        {
            openingCash = run.OpeningCash,
            closingCash = closing,
            netCash = net,
            weekTotals,
            capturedAt = DateTimeOffset.UtcNow,
            forecastRunId = run.Id
        }, JsonOptions);
    }

    public async Task SetOpeningCashAsync(decimal amount, CancellationToken cancellationToken = default)
    {
        var setting = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == "OpeningCash", cancellationToken);
        if (setting is null)
            db.AppSettings.Add(new AppSetting { Key = "OpeningCash", Value = amount.ToString("0.##") });
        else
            setting.Value = amount.ToString("0.##");
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> UpsertCustomersAsync(IEnumerable<BcCustomer> items, Guid batchId, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var item in items)
        {
            var existing = await db.BcCustomers.FirstOrDefaultAsync(x => x.ExternalId == item.ExternalId, cancellationToken);
            if (existing is null)
            {
                item.ImportBatchId = batchId;
                db.BcCustomers.Add(item);
            }
            else
            {
                existing.Name = item.Name;
                existing.PaymentTerms = item.PaymentTerms;
                existing.CreditLimit = item.CreditLimit;
                existing.AvgPaymentDays = item.AvgPaymentDays;
                existing.SourcePayloadJson = item.SourcePayloadJson;
                existing.ImportBatchId = batchId;
            }
            count++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return count;
    }

    public async Task<int> UpsertVendorsAsync(IEnumerable<BcVendor> items, Guid batchId, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var item in items)
        {
            var existing = await db.BcVendors.FirstOrDefaultAsync(x => x.ExternalId == item.ExternalId, cancellationToken);
            if (existing is null)
            {
                item.ImportBatchId = batchId;
                db.BcVendors.Add(item);
            }
            else
            {
                existing.Name = item.Name;
                existing.PaymentTerms = item.PaymentTerms;
                existing.AvgPaymentDays = item.AvgPaymentDays;
                existing.SourcePayloadJson = item.SourcePayloadJson;
                existing.ImportBatchId = batchId;
            }
            count++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return count;
    }

    public async Task<int> UpsertSalesAsync(
        IEnumerable<BcSalesInvoice> items, Guid batchId, DateOnly asOf, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var item in items)
        {
            var existing = await db.BcSalesInvoices.FirstOrDefaultAsync(x => x.ExternalId == item.ExternalId, cancellationToken);
            if (existing is null)
            {
                item.ImportBatchId = batchId;
                db.BcSalesInvoices.Add(item);
                await db.SaveChangesAsync(cancellationToken);
                db.ArOpenItems.Add(ToAr(item, asOf, batchId));
            }
            else
            {
                existing.InvoiceNumber = item.InvoiceNumber;
                existing.CustomerExternalId = item.CustomerExternalId;
                existing.CustomerName = item.CustomerName;
                existing.InvoiceDate = item.InvoiceDate;
                existing.DueDate = item.DueDate;
                existing.Amount = item.Amount;
                existing.RemainingAmount = item.RemainingAmount;
                existing.Status = item.Status;
                existing.SourcePayloadJson = item.SourcePayloadJson;
                existing.ImportBatchId = batchId;

                var ar = await db.ArOpenItems.FirstOrDefaultAsync(x => x.BcSalesInvoiceId == existing.Id, cancellationToken);
                if (ar is null)
                    db.ArOpenItems.Add(ToAr(existing, asOf, batchId));
                else
                {
                    ar.InvoiceNumber = existing.InvoiceNumber;
                    ar.CustomerExternalId = existing.CustomerExternalId;
                    ar.CustomerName = existing.CustomerName;
                    ar.InvoiceDate = existing.InvoiceDate;
                    ar.DueDate = existing.DueDate;
                    ar.Amount = existing.Amount;
                    ar.RemainingAmount = existing.RemainingAmount;
                    ar.DaysOutstanding = asOf.DayNumber - existing.InvoiceDate.DayNumber;
                    ar.DaysUntilDue = existing.DueDate.DayNumber - asOf.DayNumber;
                    ar.InsightJson = BuildArInsight(existing, asOf);
                    ar.ImportBatchId = batchId;
                    ar.SourceId = existing.Id;
                }
            }
            count++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return count;
    }

    public async Task<int> UpsertPurchasesAsync(
        IEnumerable<BcPurchaseInvoice> items, Guid batchId, DateOnly asOf, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var item in items)
        {
            var existing = await db.BcPurchaseInvoices.FirstOrDefaultAsync(x => x.ExternalId == item.ExternalId, cancellationToken);
            if (existing is null)
            {
                item.ImportBatchId = batchId;
                db.BcPurchaseInvoices.Add(item);
                await db.SaveChangesAsync(cancellationToken);
                db.ApOpenItems.Add(ToAp(item, asOf, batchId));
            }
            else
            {
                existing.InvoiceNumber = item.InvoiceNumber;
                existing.VendorExternalId = item.VendorExternalId;
                existing.VendorName = item.VendorName;
                existing.InvoiceDate = item.InvoiceDate;
                existing.DueDate = item.DueDate;
                existing.Amount = item.Amount;
                existing.RemainingAmount = item.RemainingAmount;
                existing.Status = item.Status;
                existing.SourcePayloadJson = item.SourcePayloadJson;
                existing.ImportBatchId = batchId;

                var ap = await db.ApOpenItems.FirstOrDefaultAsync(x => x.BcPurchaseInvoiceId == existing.Id, cancellationToken);
                if (ap is null)
                    db.ApOpenItems.Add(ToAp(existing, asOf, batchId));
                else
                {
                    ap.InvoiceNumber = existing.InvoiceNumber;
                    ap.VendorExternalId = existing.VendorExternalId;
                    ap.VendorName = existing.VendorName;
                    ap.InvoiceDate = existing.InvoiceDate;
                    ap.DueDate = existing.DueDate;
                    ap.Amount = existing.Amount;
                    ap.RemainingAmount = existing.RemainingAmount;
                    ap.DaysOutstanding = asOf.DayNumber - existing.InvoiceDate.DayNumber;
                    ap.DaysUntilDue = existing.DueDate.DayNumber - asOf.DayNumber;
                    ap.InsightJson = BuildApInsight(existing, asOf);
                    ap.ImportBatchId = batchId;
                    ap.SourceId = existing.Id;
                }
            }
            count++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return count;
    }

    public async Task<int> UpsertGlAsync(IEnumerable<BcGlEntry> items, Guid batchId, CancellationToken cancellationToken = default)
    {
        var count = 0;
        foreach (var item in items)
        {
            var existing = await db.BcGlEntries.FirstOrDefaultAsync(x => x.ExternalId == item.ExternalId, cancellationToken);
            if (existing is null)
            {
                item.ImportBatchId = batchId;
                db.BcGlEntries.Add(item);
            }
            else
            {
                existing.PostingDate = item.PostingDate;
                existing.AccountCode = item.AccountCode;
                existing.AccountName = item.AccountName;
                existing.Category = item.Category;
                existing.Amount = item.Amount;
                existing.SourcePayloadJson = item.SourcePayloadJson;
                existing.ImportBatchId = batchId;
            }
            count++;
        }
        await db.SaveChangesAsync(cancellationToken);
        return count;
    }

    private static ArOpenItem ToAr(BcSalesInvoice inv, DateOnly asOf, Guid batchId) => new()
    {
        BcSalesInvoiceId = inv.Id,
        InvoiceNumber = inv.InvoiceNumber,
        CustomerExternalId = inv.CustomerExternalId,
        CustomerName = inv.CustomerName,
        InvoiceDate = inv.InvoiceDate,
        DueDate = inv.DueDate,
        Amount = inv.Amount,
        RemainingAmount = inv.RemainingAmount,
        DaysOutstanding = asOf.DayNumber - inv.InvoiceDate.DayNumber,
        DaysUntilDue = inv.DueDate.DayNumber - asOf.DayNumber,
        ReviewStatus = ReviewStatus.Pending,
        InsightJson = BuildArInsight(inv, asOf),
        SourceType = nameof(LineageEntityType.BcSalesInvoice),
        SourceId = inv.Id,
        ImportBatchId = batchId
    };

    private static ApOpenItem ToAp(BcPurchaseInvoice inv, DateOnly asOf, Guid batchId) => new()
    {
        BcPurchaseInvoiceId = inv.Id,
        InvoiceNumber = inv.InvoiceNumber,
        VendorExternalId = inv.VendorExternalId,
        VendorName = inv.VendorName,
        InvoiceDate = inv.InvoiceDate,
        DueDate = inv.DueDate,
        Amount = inv.Amount,
        RemainingAmount = inv.RemainingAmount,
        DaysOutstanding = asOf.DayNumber - inv.InvoiceDate.DayNumber,
        DaysUntilDue = inv.DueDate.DayNumber - asOf.DayNumber,
        ReviewStatus = ReviewStatus.Pending,
        InsightJson = BuildApInsight(inv, asOf),
        SourceType = nameof(LineageEntityType.BcPurchaseInvoice),
        SourceId = inv.Id,
        ImportBatchId = batchId
    };

    private static string BuildArInsight(BcSalesInvoice inv, DateOnly asOf)
    {
        var daysOut = asOf.DayNumber - inv.InvoiceDate.DayNumber;
        var risk = daysOut > 60 ? "High" : daysOut > 30 ? "Medium" : "Low";
        return JsonSerializer.Serialize(new { Risk = risk, AvgPaymentDays = 38, CashImpact = inv.RemainingAmount }, JsonOptions);
    }

    private static string BuildApInsight(BcPurchaseInvoice inv, DateOnly asOf)
    {
        var daysUntil = inv.DueDate.DayNumber - asOf.DayNumber;
        var risk = daysUntil <= 7 && inv.RemainingAmount > 40_000m ? "High" : daysUntil <= 14 ? "Medium" : "Low";
        return JsonSerializer.Serialize(new { Risk = risk, AvgPaymentDays = 32, CashImpact = -inv.RemainingAmount }, JsonOptions);
    }
}
