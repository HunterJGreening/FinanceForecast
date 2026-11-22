namespace DynamicForecastHub.Domain.Entities;

/// <summary>Bank!R16:S20 — exchange rates to AUD (1 unit of currency = ? AUD).</summary>
public class FxRate : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Currency { get; set; } = "AUD";
    public decimal RateToAud { get; set; } = 1m;
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? SourceNote { get; set; }
}
