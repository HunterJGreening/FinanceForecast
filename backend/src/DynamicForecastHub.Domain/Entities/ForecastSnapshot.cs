namespace DynamicForecastHub.Domain.Entities;

/// <summary>Locked weekly forecast column (Excel Snapshots sheet).</summary>
public class ForecastSnapshot : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public int WeekNumber { get; set; }
    public DateOnly WeekCommencing { get; set; }
    /// <summary>JSON map of categoryKey → amount for Opening…Closing rows.</summary>
    public string AmountsJson { get; set; } = "{}";
    public DateTimeOffset LockedAt { get; set; } = DateTimeOffset.UtcNow;
    public string LockedBy { get; set; } = string.Empty;
}
