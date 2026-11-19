namespace DynamicForecastHub.Domain.Entities;

public class BcVendor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ExternalId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? PaymentTerms { get; set; }
    public int AvgPaymentDays { get; set; }
    public string SourcePayloadJson { get; set; } = "{}";
    public Guid? ImportBatchId { get; set; }
}
