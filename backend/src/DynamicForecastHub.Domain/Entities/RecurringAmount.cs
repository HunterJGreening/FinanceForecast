namespace DynamicForecastHub.Domain.Entities;

/// <summary>Block B typed planned cash (v2.2 has no Recurring sheet) — per line-item × week.</summary>
public class RecurringAmount : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string LineItemKey { get; set; } = string.Empty;
    public int WeekNumber { get; set; }
    public decimal Amount { get; set; }
}
