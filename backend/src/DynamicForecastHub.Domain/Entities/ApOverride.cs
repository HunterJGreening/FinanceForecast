namespace DynamicForecastHub.Domain.Entities;

/// <summary>Excel AP override side-table — keyed by bill number; survives re-import.</summary>
public class ApOverride : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateOnly? PayDate { get; set; }
    /// <summary>Pay or Hold.</summary>
    public string PayStatus { get; set; } = "Pay";
    /// <summary>Excel payment line item key (default vendor_payments).</summary>
    public string LineItemKey { get; set; } = "vendor_payments";
    public string? Note { get; set; }
}
