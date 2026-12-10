namespace DynamicForecastHub.Domain.Entities;

public class BcGlEntry : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ExternalId { get; set; } = string.Empty;
    public DateOnly PostingDate { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // Revenue, Expense, Cash
    public decimal Amount { get; set; }
    public string SourcePayloadJson { get; set; } = "{}";
    public Guid? ImportBatchId { get; set; }
    public bool IsLive { get; set; } = true;
}
