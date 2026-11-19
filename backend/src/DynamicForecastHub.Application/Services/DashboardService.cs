using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Services;

public sealed class DashboardService(IForecastQueryService forecasts) : IDashboardService
{
    public async Task<ExecutiveDashboardDto> GetExecutiveAsync(
        ForecastScenario scenario = ForecastScenario.Expected,
        CancellationToken cancellationToken = default)
    {
        var sheet = await forecasts.GetLatestSheetAsync(scenario, cancellationToken);
        if (sheet is null)
        {
            return new ExecutiveDashboardDto(
                DateTimeOffset.UtcNow, null, scenario, 0, 0, 0, 0,
                [], [], [], [], [], []);
        }

        var closing = sheet.WeeklyTotals.LastOrDefault()?.ClosingCash ?? sheet.OpeningCash;
        var totalIn = sheet.WeeklyTotals.Sum(w => w.Inflows);
        var totalOut = sheet.WeeklyTotals.Sum(w => w.Outflows);
        var cashLine = sheet.WeekContributors.FirstOrDefault()?.LineId;

        var week13CashLineId = (await forecasts.GetLatestAsync(scenario, cancellationToken))
            ?.Lines.FirstOrDefault(l => l.Flow == ForecastFlow.Cash && l.WeekNumber == 13)?.Id;

        var kpis = new List<KpiDto>
        {
            new("opening", "Opening cash", sheet.OpeningCash, "AUD", week13CashLineId),
            new("closing13", $"Cash @ week 13 ({scenario})", closing, "AUD", week13CashLineId),
            new("inflows13", "13-week receipts", totalIn, "AUD", cashLine),
            new("outflows13", "13-week payments", totalOut, "AUD",
                sheet.WeekContributors.FirstOrDefault(c => c.Flow == ForecastFlow.Outflow)?.LineId)
        };

        var topMovers = sheet.Rows
            .Where(r => r.Flow is ForecastFlow.Inflow or ForecastFlow.Outflow)
            .OrderByDescending(r => Math.Abs(r.Total))
            .Take(20)
            .Select(r =>
            {
                var peak = r.Cells
                    .Where(c => c.EffectiveAmount != 0)
                    .OrderByDescending(c => Math.Abs(c.EffectiveAmount))
                    .FirstOrDefault();
                return new TopMoverDto(
                    r.PartyName,
                    r.InvoiceNumber,
                    r.Flow,
                    peak?.Week ?? 0,
                    r.Total,
                    peak is { LineId: var id } && id != Guid.Empty ? id : null);
            })
            .ToList();

        var drivers = sheet.WeekContributors
            .OrderByDescending(c => Math.Abs(c.Amount))
            .Take(10)
            .Select(c => new DriverDto(
                $"{c.PartyName} · {c.InvoiceNumber}",
                $"Week {c.Week}",
                c.Amount,
                c.Flow == ForecastFlow.Inflow ? "inflow" : "outflow",
                c.Week,
                c.LineId))
            .ToList();

        // Single Expected model — no scenario comparison bands.
        return new ExecutiveDashboardDto(
            DateTimeOffset.UtcNow,
            sheet.RunId,
            ForecastScenario.Expected,
            sheet.OpeningCash,
            closing,
            totalIn,
            totalOut,
            kpis,
            sheet.WeeklyTotals,
            topMovers,
            drivers,
            sheet.WeekContributors,
            []);
    }

    private static ScenarioComparisonDto BuildComparison(
        ForecastScenario scenario, string band, ForecastSheetDto sheet)
    {
        var weekly = sheet.WeeklyTotals;
        var closing = weekly.LastOrDefault()?.ClosingCash ?? sheet.OpeningCash;
        var closings = weekly.Select(w => w.ClosingCash).DefaultIfEmpty(sheet.OpeningCash).ToList();
        return new ScenarioComparisonDto(
            scenario,
            band,
            sheet.OpeningCash,
            closing,
            weekly.Sum(w => w.Inflows),
            weekly.Sum(w => w.Outflows),
            closings.Min(),
            closings.Max(),
            weekly.Select(w => new ScenarioWeekCloseDto(w.Week, w.ClosingCash)).ToList());
    }
}
