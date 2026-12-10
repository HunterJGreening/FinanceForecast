using DynamicForecastHub.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicForecastHub.Application.Services;

public sealed class ActualsService(
    IAppDbContext db,
    ISetupService setupService,
    IBankService bankService,
    IServiceProvider services) : IActualsService
{
    public async Task<ActualsSheetDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var roll = services.GetRequiredService<IWeekWindowRollService>();
        await roll.EnsureWindowCurrentAsync("system.roll", rebuildForecast: true, cancellationToken);

        await bankService.EnsureDefaultRulesAsync(cancellationToken);
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var labels = SetupService.ParseLabels(setup.LineItemLabelsJson);
        var rules = await db.BankCategorisationRules.AsNoTracking()
            .OrderBy(r => r.SortOrder).ToListAsync(cancellationToken);
        var txs = await db.BankTransactions.AsNoTracking().ToListAsync(cancellationToken);

        var weekClosed = Enumerable.Range(1, 13).Select(w => w <= setup.LastClosedWeek).ToArray();
        var weeks = Enumerable.Range(1, 13).Select(setup.WeekCommencing).ToList();

        // Accumulate signed bank amounts by week × category (Ignore excluded from totals later)
        var byCatWeek = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in categories.ForecastKeys)
            byCatWeek[key] = new decimal[13];

        var openWeekNet = new decimal?[13];
        var openWeekCounts = new int?[13];

        foreach (var tx in txs)
        {
            var (key, _, week, _) = await bankService.CategoriseAsync(tx, setup, rules);
            if (week is null or < 1 or > 13) continue;
            var idx = week.Value - 1;

            if (key != "ignore" && byCatWeek.TryGetValue(key, out var arr))
                arr[idx] += tx.Amount;

            if (!weekClosed[idx])
            {
                openWeekCounts[idx] = (openWeekCounts[idx] ?? 0) + 1;
                if (key != "ignore")
                    openWeekNet[idx] = (openWeekNet[idx] ?? 0) + tx.Amount;
            }
        }

        decimal?[] AmountsFor(string key, bool isPayment)
        {
            if (!byCatWeek.TryGetValue(key, out var src))
                src = new decimal[13];
            var result = new decimal?[13];
            for (var i = 0; i < 13; i++)
            {
                if (!weekClosed[i]) { result[i] = null; continue; }
                // Receipts: positive inflows; Payments: store as positive outflow (negate bank negative)
                result[i] = isPayment ? Math.Round(-src[i], 2) : Math.Round(src[i], 2);
            }
            return result;
        }

        var rows = new List<ActualsRowDto>();
        var opening = new decimal?[13];
        var totalReceipts = new decimal?[13];
        var totalPayments = new decimal?[13];
        var net = new decimal?[13];
        var closing = new decimal?[13];

        decimal? running = null;
        for (var i = 0; i < 13; i++)
        {
            if (!weekClosed[i]) continue;
            opening[i] = i == 0 ? setup.OpeningCash : closing[i - 1];
            var receipts = categories.ReceiptKeys.Sum(k => AmountsFor(k, false)[i] ?? 0);
            var payments = categories.PaymentKeys.Sum(k => AmountsFor(k, true)[i] ?? 0);
            totalReceipts[i] = receipts;
            totalPayments[i] = payments;
            net[i] = receipts - payments;
            closing[i] = (opening[i] ?? 0) + (net[i] ?? 0);
            running = closing[i];
        }
        _ = running;

        rows.Add(new ActualsRowDto("opening", "Opening cash", "Opening", opening,
            opening.Where(a => a.HasValue).Sum(a => a!.Value)));
        foreach (var key in categories.ReceiptKeys)
        {
            rows.Add(new ActualsRowDto(key, categories.Label(key, labels), "Inflow",
                AmountsFor(key, false), Sum(AmountsFor(key, false))));
        }
        rows.Add(new ActualsRowDto("total_receipts", "Total receipts", "Total", totalReceipts, Sum(totalReceipts)));
        foreach (var key in categories.PaymentKeys)
        {
            rows.Add(new ActualsRowDto(key, categories.Label(key, labels), "Outflow",
                AmountsFor(key, true), Sum(AmountsFor(key, true))));
        }
        rows.Add(new ActualsRowDto("total_payments", "Total payments", "Total", totalPayments, Sum(totalPayments)));
        rows.Add(new ActualsRowDto("net", "Net cash flow", "Net", net, Sum(net)));
        rows.Add(new ActualsRowDto("closing", "Closing cash", "Closing", closing, Sum(closing)));

        return new ActualsSheetDto(
            setup.Week1Commencing,
            setup.LastClosedWeek,
            weeks,
            weekClosed,
            rows,
            openWeekNet,
            openWeekCounts);
    }

    private static decimal Sum(decimal?[] amounts) => amounts.Where(a => a.HasValue).Sum(a => a!.Value);
}
