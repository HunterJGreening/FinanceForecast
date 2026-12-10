using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Domain.Entities;

public class ApOpenItem : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BcPurchaseInvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string VendorExternalId { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal RemainingAmount { get; set; }
    /// <summary>Invoice currency from Rules supplier map (blank/AUD = no conversion).</summary>
    public string? Currency { get; set; }
    /// <summary>FX rate applied to convert RemainingAmount → OutstandingAud.</summary>
    public decimal? FxRateToAud { get; set; }
    /// <summary>Outstanding in AUD after FX (workbook AP!H). Null → treat RemainingAmount as AUD.</summary>
    public decimal? OutstandingAud { get; set; }
    /// <summary>FX status: AUD, FX CONVERTED, MISSING FX RATE, CHECK CURRENCY.</summary>
    public string? FxStatus { get; set; }
    /// <summary>ISO-ish country / region code for visual indicators (AU, NZ, US, EU…).</summary>
    public string? Country { get; set; }
    public int DaysOutstanding { get; set; }
    public int DaysUntilDue { get; set; }
    public ReviewStatus ReviewStatus { get; set; } = ReviewStatus.Pending;
    public string? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string InsightJson { get; set; } = "{}";
    public string SourceType { get; set; } = nameof(LineageEntityType.BcPurchaseInvoice);
    public Guid SourceId { get; set; }
    public Guid? ImportBatchId { get; set; }
    public bool IsLive { get; set; } = true;
}
