namespace DynamicForecastHub.Domain.Entities;

/// <summary>Singleton Excel Setup sheet — week calendar, lags, buffer, labels.</summary>
public class ForecastSetup : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string BusinessName { get; set; } = "Your Business Pty Ltd";
    public string Currency { get; set; } = "AUD";
    /// <summary>Week 1 commencing — must be a Monday.</summary>
    public DateOnly Week1Commencing { get; set; } = AlignToMonday(DateOnly.FromDateTime(DateTime.UtcNow.Date));
    public decimal OpeningCash { get; set; } = 446_053.55m;
    public decimal MinimumCashBuffer { get; set; } = 50_000m;
    /// <summary>0–13: weeks up to this use bank actuals in the rolling forecast.</summary>
    public int LastClosedWeek { get; set; }
    public int ArLagDays { get; set; } = 7;
    /// <summary>Excel Setup!B10 — suppliers paid this many days after due (default 45).</summary>
    public int ApLagDays { get; set; } = 45;
    /// <summary>JSON map of line-item key → custom label.</summary>
    public string LineItemLabelsJson { get; set; } = "{}";
    /// <summary>Optional bank statement closing balance for reconciliation.</summary>
    public decimal? StatementClosingBalance { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public static DateOnly AlignToMonday(DateOnly date)
    {
        var dow = (int)date.DayOfWeek; // Sunday=0
        var offset = dow == 0 ? -6 : 1 - dow;
        return date.AddDays(offset);
    }

    public DateOnly WeekCommencing(int weekNumber)
    {
        if (weekNumber is < 1 or > 13) throw new ArgumentOutOfRangeException(nameof(weekNumber));
        return Week1Commencing.AddDays((weekNumber - 1) * 7);
    }

    /// <summary>
    /// Excel week: INT((cashDate - week1) / 7) + 1. Overdue (before week1) → 1.
    /// Returns null when beyond week 13.
    /// </summary>
    public int? WeekForCashDate(DateOnly cashDate)
    {
        if (cashDate < Week1Commencing) return 1;
        var week = (cashDate.DayNumber - Week1Commencing.DayNumber) / 7 + 1;
        if (week > 13) return null;
        return week;
    }
}
