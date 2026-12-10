namespace DynamicForecastHub.Domain.Entities;

public class BcCustomer : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ExternalId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? PaymentTerms { get; set; }
    public decimal CreditLimit { get; set; }
    public int AvgPaymentDays { get; set; }
    public string SourcePayloadJson { get; set; } = "{}";
    public Guid? ImportBatchId { get; set; }
    public bool IsLive { get; set; } = true;
}
