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

    public async Task<ImportBatch> BeginBatchAsync(string source, CancellationToken cancellationToken = default)
    {
        var batch = new ImportBatch
        {
            Status = "Running",
            StartedAt = DateTimeOffset.UtcNow,
            Source = source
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
        await ClearForecastsAsync(cancellationToken);
        db.ValidationResults.RemoveRange(db.ValidationResults);
        db.ArOpenItems.RemoveRange(db.ArOpenItems);
        db.ApOpenItems.RemoveRange(db.ApOpenItems);
        db.BcSalesInvoices.RemoveRange(db.BcSalesInvoices);
        db.BcPurchaseInvoices.RemoveRange(db.BcPurchaseInvoices);
        db.BcCustomers.RemoveRange(db.BcCustomers);
        db.BcVendors.RemoveRange(db.BcVendors);
        db.BcGlEntries.RemoveRange(db.BcGlEntries);
        db.HistoricalWeekStats.RemoveRange(db.HistoricalWeekStats);
        await db.SaveChangesAsync(cancellationToken);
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
        await ClearForecastsAsync(cancellationToken);
        db.ValidationResults.RemoveRange(
            db.ValidationResults.Where(v => v.EntityType == nameof(LineageEntityType.ArOpenItem)
                || v.EntityType == nameof(LineageEntityType.BcSalesInvoice)));
        db.ArOpenItems.RemoveRange(db.ArOpenItems);
        db.BcSalesInvoices.RemoveRange(db.BcSalesInvoices);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearApDatasetAsync(CancellationToken cancellationToken = default)
    {
        await ClearForecastsAsync(cancellationToken);
        db.ValidationResults.RemoveRange(
            db.ValidationResults.Where(v => v.EntityType == nameof(LineageEntityType.ApOpenItem)
                || v.EntityType == nameof(LineageEntityType.BcPurchaseInvoice)));
        db.ApOpenItems.RemoveRange(db.ApOpenItems);
        db.BcPurchaseInvoices.RemoveRange(db.BcPurchaseInvoices);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task ClearForecastsAsync(CancellationToken cancellationToken)
    {
        db.ForecastAdjustments.RemoveRange(db.ForecastAdjustments);
        db.ForecastLines.RemoveRange(db.ForecastLines);
        db.ForecastRuns.RemoveRange(db.ForecastRuns);
        await db.SaveChangesAsync(cancellationToken);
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
