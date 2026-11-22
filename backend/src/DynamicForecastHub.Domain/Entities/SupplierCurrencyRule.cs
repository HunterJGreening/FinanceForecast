namespace DynamicForecastHub.Domain.Entities;

/// <summary>Rules!E:F — AP supplier exact name → invoice currency.</summary>
public class SupplierCurrencyRule : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string SupplierName { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    public string? Note { get; set; }
}
