using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Domain.Entities;

public class ArOpenItem : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BcSalesInvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string CustomerExternalId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal RemainingAmount { get; set; }
    public string? Currency { get; set; }
    public decimal? FxRateToAud { get; set; }
    public decimal? OutstandingAud { get; set; }
    public string? FxStatus { get; set; }
    /// <summary>ISO-ish country / region code for visual indicators (AU, NZ, US, EU…).</summary>
    public string? Country { get; set; }
    /// <summary>Receipt line key; default customer_receipts.</summary>
    public string? LineItemKey { get; set; }
    public int DaysOutstanding { get; set; }
    public int DaysUntilDue { get; set; }
    public ReviewStatus ReviewStatus { get; set; } = ReviewStatus.Pending;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string InsightJson { get; set; } = "{}";
    public string SourceType { get; set; } = nameof(LineageEntityType.BcSalesInvoice);
    public Guid SourceId { get; set; }
    public Guid? ImportBatchId { get; set; }
    public bool IsLive { get; set; } = true;
}
