namespace DynamicForecastHub.Domain.Entities;

public class BcSalesInvoice : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ExternalId { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string CustomerExternalId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public DateOnly InvoiceDate { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal RemainingAmount { get; set; }
    public string Currency { get; set; } = "AUD";
    public string Status { get; set; } = "Open";
    public string SourcePayloadJson { get; set; } = "{}";
    public Guid? ImportBatchId { get; set; }
    public bool IsLive { get; set; } = true;
}
