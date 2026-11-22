using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Domain.Entities;

public class ForecastLine : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ForecastRunId { get; set; }
    public ForecastRun? ForecastRun { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public int HorizonDays { get; set; }
    public int WeekNumber { get; set; }
    public ForecastCategory Category { get; set; }
    public ForecastScenario Scenario { get; set; }
    public ForecastFlow Flow { get; set; }
    public decimal Amount { get; set; }
    public string PartyName { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public Guid? SourceId { get; set; }
}
