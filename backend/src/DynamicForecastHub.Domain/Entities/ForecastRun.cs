namespace DynamicForecastHub.Domain.Entities;

public class ForecastRun : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedBy { get; set; } = string.Empty;
    public DateOnly AsOfDate { get; set; }
    public decimal OpeningCash { get; set; }
    public string Status { get; set; } = "Completed";
    public string? Notes { get; set; }
    public bool IsLive { get; set; } = true;
    public ICollection<ForecastLine> Lines { get; set; } = new List<ForecastLine>();
}
