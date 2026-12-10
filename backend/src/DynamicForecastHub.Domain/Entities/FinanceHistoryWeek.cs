namespace DynamicForecastHub.Domain.Entities;

/// <summary>
/// Permanent archive of a finished forecast week that has rolled off the live 13-week window.
/// Immutable after insert (no delete API).
/// </summary>
public class FinanceHistoryWeek : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Monday commencing of the archived week.</summary>
    public DateOnly WeekCommencing { get; set; }
    public decimal OpeningCash { get; set; }
    public decimal ClosingCash { get; set; }
    public decimal NetCash { get; set; }
    /// <summary>JSON map of categoryKey → amount (opening…closing style rows included).</summary>
    public string AmountsJson { get; set; } = "{}";
    /// <summary>auto_roll | manual_lock</summary>
    public string Source { get; set; } = "auto_roll";
    public DateTimeOffset ClosedAt { get; set; } = DateTimeOffset.UtcNow;
    public string ClosedBy { get; set; } = string.Empty;
}
