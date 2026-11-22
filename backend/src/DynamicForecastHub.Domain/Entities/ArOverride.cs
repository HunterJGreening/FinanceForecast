namespace DynamicForecastHub.Domain.Entities;

/// <summary>Excel AR override side-table — keyed by invoice number; survives re-import.</summary>
public class ArOverride : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateOnly? ExpectedReceiptDate { get; set; }
    /// <summary>Include or Exclude.</summary>
    public string IncludeStatus { get; set; } = "Include";
    /// <summary>Receipt line key override (default customer_receipts).</summary>
    public string LineItemKey { get; set; } = "customer_receipts";
    public string? Note { get; set; }
}
