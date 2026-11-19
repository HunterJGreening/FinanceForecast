using System.Globalization;
using DynamicForecastHub.Domain.Entities;

namespace DynamicForecastHub.Infrastructure.Bc;

/// <summary>
/// Builds W1–W13 averages from payment-history rows using ISO week-of-year
/// alignment against the forecast horizon, over a 1–5 year lookback.
/// </summary>
public static class HistoricalWeekProfileBuilder
{
    private const int MaxParties = 48;

    public static List<HistoricalWeekStat> Build(
        IReadOnlyList<Dictionary<string, string>> arRows,
        IReadOnlyList<Dictionary<string, string>> apRows,
        DateOnly forecastAsOf,
        IReadOnlyCollection<string>? ensurePartyIds = null)
    {
        var events = new List<HistEvent>();
        events.AddRange(ParseEvents(arRows, inflow: true));
        events.AddRange(ParseEvents(apRows, inflow: false));
        if (events.Count == 0) return [];

        var maxDate = events.Max(e => e.Date);
        var minDate = events.Min(e => e.Date);

        // Use up to 5 years of history ending at the latest observed clearing/due date.
        // (Excluding only the last year is optional per ISO week when older years exist.)
        var lookbackEnd = maxDate;
        var lookbackStart = maxDate.AddYears(-5);
        if (lookbackStart < minDate) lookbackStart = minDate;
        var window = events.Where(e => e.Date >= lookbackStart && e.Date <= lookbackEnd).ToList();
        if (window.Count == 0) return [];

        var stats = new List<HistoricalWeekStat>();

        // Portfolio-wide averages → fills Historical avg · AR/AP rows (W1–W13)
        stats.AddRange(BuildForParty(window, null, "ALL", forecastAsOf, lookbackStart, lookbackEnd, inflow: true));
        stats.AddRange(BuildForParty(window, null, "ALL", forecastAsOf, lookbackStart, lookbackEnd, inflow: false));

        var topParties = window
            .GroupBy(e => (e.Inflow, e.PartyId, e.PartyName))
            .Select(g => new { g.Key.Inflow, g.Key.PartyId, g.Key.PartyName, Sum = g.Sum(x => x.Amount) })
            .OrderByDescending(x => x.Sum)
            .Take(MaxParties)
            .ToList();

        var ensure = ensurePartyIds?.ToHashSet(StringComparer.OrdinalIgnoreCase)
                     ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Always include parties present on imported open items
        foreach (var ev in window.GroupBy(e => (e.Inflow, e.PartyId, e.PartyName)))
        {
            if (!ensure.Contains(ev.Key.PartyId)) continue;
            if (topParties.Any(t => t.PartyId == ev.Key.PartyId && t.Inflow == ev.Key.Inflow)) continue;
            topParties.Add(new
            {
                ev.Key.Inflow,
                ev.Key.PartyId,
                ev.Key.PartyName,
                Sum = ev.Sum(x => x.Amount)
            });
        }

        foreach (var p in topParties)
        {
            stats.AddRange(BuildForParty(
                window.Where(e => e.Inflow == p.Inflow && e.PartyId == p.PartyId).ToList(),
                p.PartyId, p.PartyName, forecastAsOf, lookbackStart, lookbackEnd, p.Inflow));
        }

        return stats;
    }

    private static List<HistoricalWeekStat> BuildForParty(
        IReadOnlyList<HistEvent> events,
        string? partyId,
        string partyName,
        DateOnly forecastAsOf,
        DateOnly lookbackStart,
        DateOnly lookbackEnd,
        bool inflow)
    {
        var flowEvents = events.Where(e => e.Inflow == inflow).ToList();
        if (flowEvents.Count == 0) return [];

        var result = new List<HistoricalWeekStat>();
        var flow = inflow ? "Inflow" : "Outflow";

        for (var week = 1; week <= 13; week++)
        {
            var targetIso = IsoWeek(forecastAsOf.AddDays(week * 7));
            // Sum per calendar year for that ISO week, then average across years.
            // Prefer years at least 1 year before lookbackEnd when 2+ older years exist.
            var rawYears = flowEvents
                .Where(e => IsoWeek(e.Date) == targetIso)
                .GroupBy(e => e.Date.Year)
                .Select(g => new { Year = g.Key, Sum = g.Sum(x => x.Amount), N = g.Count() })
                .OrderBy(y => y.Year)
                .ToList();

            var cutoffYear = lookbackEnd.AddYears(-1).Year;
            var preferredYears = rawYears.Where(y => y.Year <= cutoffYear).ToList();
            var byYear = preferredYears.Count >= 1 ? preferredYears : rawYears;

            if (byYear.Count == 0) continue;

            var avg = byYear.Average(y => (double)y.Sum);
            if (avg <= 0) continue;

            result.Add(new HistoricalWeekStat
            {
                PartyExternalId = partyId,
                PartyName = partyName,
                Flow = flow,
                WeekNumber = week,
                AverageAmount = Math.Round((decimal)avg, 2),
                ObservationCount = byYear.Sum(y => y.N),
                YearCount = byYear.Count,
                LookbackStart = lookbackStart,
                LookbackEnd = lookbackEnd
            });
        }

        return result;
    }

    private static List<HistEvent> ParseEvents(IReadOnlyList<Dictionary<string, string>> rows, bool inflow)
    {
        var list = new List<HistEvent>();
        foreach (var row in rows)
        {
            var amount = ParseDecimal(Get(row, "RemainingAmount", "Amount"));
            if (amount <= 0) continue;
            var date = ParseDate(Get(row, "ClearingDate", "DueDate", "InvoiceDate",
                "Clearing_date", "Net_Due_Date", "Doc_Date"));
            var partyId = Get(row, "PartyId", "Cust_Num") ?? "UNKNOWN";
            var partyName = Get(row, "PartyName", "Customer_Name") ?? partyId;
            if (!inflow && !partyId.StartsWith("V-", StringComparison.OrdinalIgnoreCase))
                partyId = $"V-{partyId}";
            list.Add(new HistEvent(date, amount, partyId, partyName, inflow));
        }
        return list;
    }

    private static int IsoWeek(DateOnly d) =>
        ISOWeek.GetWeekOfYear(d.ToDateTime(TimeOnly.MinValue));

    private static string? Get(IReadOnlyDictionary<string, string> row, params string[] names)
    {
        foreach (var name in names)
        {
            if (row.TryGetValue(name, out var v) && !string.IsNullOrWhiteSpace(v)) return v;
            var match = row.FirstOrDefault(kv =>
                new string(kv.Key.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray())
                == new string(name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()));
            if (!string.IsNullOrWhiteSpace(match.Value)) return match.Value;
        }
        return null;
    }

    private static DateOnly ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return DateOnly.FromDateTime(DateTime.UtcNow.Date);
        if (DateOnly.TryParse(value, CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var d))
            return d;
        if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var dt))
            return DateOnly.FromDateTime(dt);
        return DateOnly.FromDateTime(DateTime.UtcNow.Date);
    }

    private static decimal ParseDecimal(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0m;
        return decimal.TryParse(value.Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var d)
            ? d : 0m;
    }

    private readonly record struct HistEvent(
        DateOnly Date, decimal Amount, string PartyId, string PartyName, bool Inflow);
}
