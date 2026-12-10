using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;

namespace DynamicForecastHub.Infrastructure.Bc;

public sealed class MockBcImportService(IOpenItemImportWriter writer) : IMockBcImportService
{
    public async Task<ImportBatch> RunImportAsync(string actor, CancellationToken cancellationToken = default)
    {
        await writer.ClearOperationalDatasetAsync(cancellationToken);

        var batch = await writer.BeginBatchAsync("MockBusinessCentral", cancellationToken: cancellationToken);
        var asOf = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var demo = DemoBcData.Build(asOf);

        batch.CustomerCount = await writer.UpsertCustomersAsync(demo.Customers, batch.Id, cancellationToken);
        batch.VendorCount = await writer.UpsertVendorsAsync(demo.Vendors, batch.Id, cancellationToken);
        batch.SalesInvoiceCount = await writer.UpsertSalesAsync(demo.SalesInvoices, batch.Id, asOf, cancellationToken);
        batch.PurchaseInvoiceCount = await writer.UpsertPurchasesAsync(demo.PurchaseInvoices, batch.Id, asOf, cancellationToken);
        batch.GlEntryCount = await writer.UpsertGlAsync(demo.GlEntries, batch.Id, cancellationToken);
        await writer.SetOpeningCashAsync(1_250_000m, cancellationToken);

        await writer.CompleteBatchAsync(
            batch,
            actor,
            "Mock Business Central import completed (idempotent by ExternalId).",
            cancellationToken);
        return batch;
    }
}
