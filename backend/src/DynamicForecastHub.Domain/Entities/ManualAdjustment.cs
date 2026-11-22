namespace DynamicForecastHub.Domain.Entities;

/// <summary>Excel Adjustments log — Active rows feed Forecast block B.</summary>
public class ManualAdjustment : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly LoggedDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.Date);
    public int WeekNumber { get; set; }
    public string LineItemKey { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    /// <summary>Active or Reversed.</summary>
    public string Status { get; set; } = "Active";
    public string LoggedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
