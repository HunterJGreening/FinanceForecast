namespace DynamicForecastHub.Domain.Entities;

public class ImportBatch : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public string Status { get; set; } = "Running";
    public string Source { get; set; } = "MockBusinessCentral";
    public int CustomerCount { get; set; }
    public int VendorCount { get; set; }
    public int SalesInvoiceCount { get; set; }
    public int PurchaseInvoiceCount { get; set; }
    public int GlEntryCount { get; set; }
    public string? Message { get; set; }
    public string? FileName { get; set; }
    /// <summary>When this batch's live data was superseded by a newer import.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }
    /// <summary>Weekly cashflow totals captured at archive time (JSON).</summary>
    public string? CashflowSnapshotJson { get; set; }
}
