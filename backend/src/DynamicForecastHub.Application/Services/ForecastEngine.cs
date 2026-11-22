using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

/// <summary>
/// Builds a single Expected 13-week schedule from AR/AP (Setup lag + overrides)
/// + Block-B planned cash (Recurring helper). Matches workbook v2.2 (no scenarios).
/// </summary>
public sealed class ForecastEngine(
    IAppDbContext db,
    IAuditService audit,
    ISetupService setupService,
    IRecurringService recurring,
    IFxService fxService) : IForecastEngine
{
    private const int WeekCount = 13;

    public async Task<ForecastRun> RunAsync(string actor, CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var asOf = setup.Week1Commencing;
        var openingCash = setup.OpeningCash;
        var scenario = ForecastScenario.Expected;

        await fxService.RefreshAllOpenItemFxAsync(actor, cancellationToken);

        var arOverrides = (await db.ArOverrides.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
        var apOverrides = (await db.ApOverrides.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);

        var ar = await db.ArOpenItems.ToListAsync(cancellationToken);
        var ap = await db.ApOpenItems.ToListAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var receiptKeys = new HashSet<string>(categories.ReceiptKeys, StringComparer.OrdinalIgnoreCase);
        var paymentKeys = new HashSet<string>(categories.PaymentKeys, StringComparer.OrdinalIgnoreCase);

        var run = new ForecastRun
        {
            CreatedBy = actor,
            AsOfDate = asOf,
            OpeningCash = openingCash,
            Status = "Completed",
            Notes = $"v2.2 Expected-only; AR={ar.Count}, AP={ap.Count}; week1={asOf:yyyy-MM-dd}"
        };

        foreach (var item in ar)
        {
            arOverrides.TryGetValue(item.InvoiceNumber, out var ov);
            if (ov?.IncludeStatus == "Exclude") continue;

            var cashDate = ov?.ExpectedReceiptDate ?? item.DueDate.AddDays(setup.ArLagDays);
            if (cashDate < setup.Week1Commencing) cashDate = setup.Week1Commencing;
            var week = setup.WeekForCashDate(cashDate);
            if (week is null) continue;

            var amount = Math.Round(item.OutstandingAud ?? item.RemainingAmount, 2);
            var lineKey = CashflowLineItemCatalog.MigrateLegacyKey(
                ov?.LineItemKey ?? item.LineItemKey ?? "customer_receipts");
            if (!receiptKeys.Contains(lineKey))
                lineKey = "customer_receipts";

            run.Lines.Add(MakeLine(
                setup, week.Value, scenario, ForecastFlow.Inflow, ForecastCategory.Revenue,
                amount, item.CustomerName, item.InvoiceNumber,
                $"{item.CustomerName} · {item.InvoiceNumber}",
                $"Customer receipt W{week}",
                nameof(LineageEntityType.ArOpenItem), item.Id,
                lineKey));
        }

        foreach (var item in ap)
        {
            apOverrides.TryGetValue(item.InvoiceNumber, out var ov);
            if (ov?.PayStatus == "Hold") continue;

            var lineKey = CashflowLineItemCatalog.MigrateLegacyKey(
                ov?.LineItemKey ?? CashflowLineItemCatalog.ApDefaultKey);
            if (!paymentKeys.Contains(lineKey))
                lineKey = CashflowLineItemCatalog.ApDefaultKey;

            var cashDate = ov?.PayDate ?? item.DueDate.AddDays(setup.ApLagDays);
            if (cashDate < setup.Week1Commencing) cashDate = setup.Week1Commencing;
            var week = setup.WeekForCashDate(cashDate);
            if (week is null) continue;

            var remainingAud = item.OutstandingAud ?? item.RemainingAmount;
            var amount = Math.Round(remainingAud, 2);
            run.Lines.Add(MakeLine(
                setup, week.Value, scenario, ForecastFlow.Outflow, ForecastCategory.Expense,
                amount, item.VendorName, item.InvoiceNumber,
                $"{item.VendorName} · {item.InvoiceNumber}",
                $"AP {lineKey} W{week}",
                nameof(LineageEntityType.ApOpenItem), item.Id,
                lineKey));
        }

        // Companies never sit in two weeks. Prefer weeks from cash-date overrides so AR/AP
        // overrides actually move the company (instead of snapping back to the largest week).
        ConsolidatePartyWeeks(run.Lines.ToList(), setup, arOverrides, apOverrides);

        await recurring.AddLinesForScenarioAsync(run, scenario, setup, cancellationToken);

        decimal running = openingCash;
        for (var week = 1; week <= WeekCount; week++)
        {
            var inflow = run.Lines
                .Where(l => l.Scenario == scenario && l.WeekNumber == week && l.Flow == ForecastFlow.Inflow)
                .Sum(l => l.Amount);
            var outflow = run.Lines
                .Where(l => l.Scenario == scenario && l.WeekNumber == week && l.Flow == ForecastFlow.Outflow)
                .Sum(l => l.Amount);
            running += inflow - outflow;

            run.Lines.Add(MakeLine(
                setup, week, scenario, ForecastFlow.Cash, ForecastCategory.Cash,
                Math.Round(running, 2), "Cash position", $"W{week:00}-CASH",
                $"Closing cash · Week {week}",
                "Opening + receipts − payments",
                ar.FirstOrDefault() is not null
                    ? nameof(LineageEntityType.ArOpenItem)
                    : nameof(LineageEntityType.ApOpenItem),
                ar.FirstOrDefault()?.Id ?? ap.FirstOrDefault()?.Id,
                null));
        }

        foreach (var line in run.Lines)
            line.ForecastRunId = run.Id;

        db.ForecastRuns.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Forecast.Run", nameof(ForecastRun), run.Id,
            new { run.OpeningCash, LineCount = run.Lines.Count, Weeks = WeekCount }, cancellationToken);
        return run;
    }

    private static ForecastLine MakeLine(
        ForecastSetup setup, int week, ForecastScenario scenario, ForecastFlow flow,
        ForecastCategory category, decimal amount, string party, string invoice,
        string label, string explanation, string sourceType, Guid? sourceId,
        string? lineItemKey)
    {
        var source = lineItemKey is null || flow == ForecastFlow.Cash
            ? sourceType
            : $"{sourceType}|{lineItemKey}";

        return new()
        {
            WeekNumber = week,
            HorizonDays = week * 7,
            PeriodEnd = setup.WeekCommencing(week).AddDays(6),
            Category = category,
            Scenario = scenario,
            Flow = flow,
            Amount = amount,
            PartyName = party,
            InvoiceNumber = invoice,
            Label = label,
            Explanation = explanation,
            SourceType = source,
            SourceId = sourceId
        };
    }

    /// <summary>
    /// AR/AP companies must appear in a single week per cashflow line.
    /// If any invoice has a cash-date override, that override week wins (whole company moves there).
    /// Otherwise use the week with the largest abs total.
    /// </summary>
    private static void ConsolidatePartyWeeks(
        IList<ForecastLine> lines,
        ForecastSetup setup,
        IReadOnlyDictionary<string, ArOverride> arOverrides,
        IReadOnlyDictionary<string, ApOverride> apOverrides)
    {
        var invoiceLines = lines
            .Where(l => l.Flow is ForecastFlow.Inflow or ForecastFlow.Outflow)
            .Where(l =>
                l.SourceType.StartsWith(nameof(LineageEntityType.ArOpenItem), StringComparison.Ordinal)
                || l.SourceType.StartsWith(nameof(LineageEntityType.ApOpenItem), StringComparison.Ordinal))
            .ToList();

        foreach (var group in invoiceLines.GroupBy(
                     l => (Party: l.PartyName.Trim(), Key: LineItemKeyOf(l)),
                     StringPairComparer.Instance))
        {
            var weekTotals = group
                .GroupBy(l => l.WeekNumber)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Amount));
            if (weekTotals.Count <= 1) continue;

            var overrideWeekTotals = new Dictionary<int, decimal>();
            foreach (var line in group)
            {
                var hasDateOverride = false;
                if (line.Flow == ForecastFlow.Inflow)
                {
                    hasDateOverride = arOverrides.TryGetValue(line.InvoiceNumber, out var aro)
                        && aro.ExpectedReceiptDate is not null;
                }
                else
                {
                    hasDateOverride = apOverrides.TryGetValue(line.InvoiceNumber, out var apo)
                        && apo.PayDate is not null;
                }

                if (!hasDateOverride) continue;
                overrideWeekTotals[line.WeekNumber] =
                    overrideWeekTotals.GetValueOrDefault(line.WeekNumber) + line.Amount;
            }

            var pool = overrideWeekTotals.Count > 0 ? overrideWeekTotals : weekTotals;
            var targetWeek = pool
                .OrderByDescending(kv => Math.Abs(kv.Value))
                .ThenBy(kv => kv.Key)
                .First().Key;

            foreach (var line in group)
            {
                if (line.WeekNumber == targetWeek) continue;
                line.WeekNumber = targetWeek;
                line.HorizonDays = targetWeek * 7;
                line.PeriodEnd = setup.WeekCommencing(targetWeek).AddDays(6);
                line.Explanation = overrideWeekTotals.Count > 0
                    ? $"{line.Explanation} · override week W{targetWeek}"
                    : $"{line.Explanation} · consolidated → W{targetWeek}";
            }
        }
    }

    private static string LineItemKeyOf(ForecastLine line)
    {
        var pipe = line.SourceType.IndexOf('|');
        return pipe >= 0 && pipe < line.SourceType.Length - 1
            ? line.SourceType[(pipe + 1)..]
            : line.Flow == ForecastFlow.Inflow ? "customer_receipts" : CashflowLineItemCatalog.ApDefaultKey;
    }

    private sealed class StringPairComparer : IEqualityComparer<(string Party, string Key)>
    {
        public static readonly StringPairComparer Instance = new();
        public bool Equals((string Party, string Key) x, (string Party, string Key) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Party, y.Party)
            && StringComparer.OrdinalIgnoreCase.Equals(x.Key, y.Key);
        public int GetHashCode((string Party, string Key) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Party),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key));
    }
}
