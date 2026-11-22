using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Domain.Entities;

public class ForecastAdjustment : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ForecastLineId { get; set; }
    public Guid ForecastRunId { get; set; }
    public decimal OriginalAmount { get; set; }
    public decimal NewAmount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string AdjustedBy { get; set; } = string.Empty;
    public DateTimeOffset AdjustedAt { get; set; } = DateTimeOffset.UtcNow;
    public ForecastScenario Scenario { get; set; }
    public string SourceType { get; set; } = nameof(LineageEntityType.ForecastLine);
    public Guid SourceId { get; set; }
}
