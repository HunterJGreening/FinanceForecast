namespace DynamicForecastHub.Domain.Entities;

/// <summary>
/// Average cash movement for forecast week 1–13, learned from historical
/// clearing/due dates in a 1–5 year lookback window (ISO week-of-year aligned).
/// </summary>
public class HistoricalWeekStat : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Null = portfolio-wide average for this flow.</summary>
    public string? PartyExternalId { get; set; }
    public string PartyName { get; set; } = "ALL";
    /// <summary>Inflow or Outflow</summary>
    public string Flow { get; set; } = "Inflow";
    public int WeekNumber { get; set; }
    public decimal AverageAmount { get; set; }
    public int ObservationCount { get; set; }
    public int YearCount { get; set; }
    public DateOnly LookbackStart { get; set; }
    public DateOnly LookbackEnd { get; set; }
}
