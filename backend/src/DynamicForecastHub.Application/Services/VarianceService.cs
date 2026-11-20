using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Services;

public sealed class VarianceService(
    ISetupService setupService,
    IActualsService actualsService,
    ISnapshotService snapshotService,
    IForecastQueryService forecasts) : IVarianceService
{
    public async Task<VarianceSheetDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var labels = SetupService.ParseLabels(setup.LineItemLabelsJson);
        var actuals = await actualsService.GetAsync(cancellationToken);
        var snaps = await snapshotService.GetAsync(cancellationToken);
        var adjusted = await forecasts.GetLatestCashflowAsync(
            ForecastScenario.Expected, "adjusted", cancellationToken);

        decimal?[] Actual(string key) =>
            actuals.Rows.FirstOrDefault(r => r.CategoryKey == key)?.WeekAmounts.ToArray()
            ?? new decimal?[13];

        decimal ForecastAmount(string key, int week)
        {
            var snap = snaps.Weeks.FirstOrDefault(w => w.WeekNumber == week);
            if (snap is { Locked: true, Amounts: not null } && snap.Amounts.TryGetValue(key, out var locked))
                return locked;

            var row = adjusted?.Rows.FirstOrDefault(r => r.CategoryKey == key);
            if (row is not null && row.WeekAmounts.Count >= week)
                return row.WeekAmounts[week - 1];
            return 0;
        }

        var basis = Enumerable.Range(1, 13)
            .Select(w => snaps.Statuses[w - 1] == "Locked" ? "Snapshot" : "Live")
            .ToList();

        decimal?[] VarReceipts(string key)
        {
            var act = Actual(key);
            var result = new decimal?[13];
            for (var i = 0; i < 13; i++)
            {
                if (!actuals.WeekClosed[i] || act[i] is null) { result[i] = null; continue; }
                result[i] = Math.Round(act[i]!.Value - ForecastAmount(key, i + 1), 2);
            }
            return result;
        }

        decimal?[] VarPayments(string key)
        {
            var act = Actual(key);
            var result = new decimal?[13];
            for (var i = 0; i < 13; i++)
            {
                if (!actuals.WeekClosed[i] || act[i] is null) { result[i] = null; continue; }
                result[i] = Math.Round(ForecastAmount(key, i + 1) - act[i]!.Value, 2);
            }
            return result;
        }

        var rows = new List<VarianceRowDto>();
        var receiptVars = new List<decimal?[]>();
        foreach (var key in categories.ReceiptKeys)
        {
            var v = VarReceipts(key);
            receiptVars.Add(v);
            rows.Add(Row(key, categories.Label(key, labels), "Inflow", v));
        }

        var receiptsVar = new decimal?[13];
        for (var i = 0; i < 13; i++)
        {
            if (!actuals.WeekClosed[i]) continue;
            receiptsVar[i] = receiptVars.Sum(p => p[i] ?? 0);
        }
        rows.Add(Row("receipts_variance", "Receipts variance", "Total", receiptsVar));

        var payVars = new List<decimal?[]>();
        foreach (var key in categories.PaymentKeys)
        {
            var v = VarPayments(key);
            payVars.Add(v);
            rows.Add(Row(key, categories.Label(key, labels), "Outflow", v));
        }

        var paymentsVar = new decimal?[13];
        for (var i = 0; i < 13; i++)
        {
            if (!actuals.WeekClosed[i]) continue;
            paymentsVar[i] = payVars.Sum(p => p[i] ?? 0);
        }
        rows.Add(Row("payments_variance", "Payments variance", "Total", paymentsVar));

        var netVar = SumPair(receiptsVar, paymentsVar);
        rows.Add(Row("net_variance", "Net cash flow variance", "Net", netVar));

        var cumulative = new decimal?[13];
        decimal run = 0;
        for (var i = 0; i < 13; i++)
        {
            if (!actuals.WeekClosed[i] || netVar[i] is null) continue;
            run += netVar[i]!.Value;
            cumulative[i] = run;
        }
        rows.Add(Row("cumulative_variance", "Cumulative net variance", "Net", cumulative));

        var forecastClosing = new decimal?[13];
        var actualClosing = Actual("closing");
        var closingVar = new decimal?[13];
        var forecastNet = new decimal?[13];
        var actualNet = Actual("net");
        var netPct = new decimal?[13];
        for (var i = 0; i < 13; i++)
        {
            forecastClosing[i] = ForecastAmount("closing", i + 1);
            forecastNet[i] = ForecastAmount("net", i + 1);
            if (actuals.WeekClosed[i] && actualClosing[i] is decimal ac)
                closingVar[i] = Math.Round(ac - (forecastClosing[i] ?? 0), 2);
            // Workbook: net variance % of forecast = netVar / ABS(forecast net)
            if (actuals.WeekClosed[i] && netVar[i] is decimal nv && forecastNet[i] is decimal fn && fn != 0)
                netPct[i] = Math.Round(nv / Math.Abs(fn), 4);
        }

        return new VarianceSheetDto(
            Enumerable.Range(1, 13).Select(setup.WeekCommencing).ToList(),
            actuals.WeekClosed.ToList(),
            basis,
            rows,
            forecastClosing,
            actualClosing,
            closingVar,
            netPct,
            forecastNet,
            actualNet);
    }

    private static VarianceRowDto Row(string key, string label, string kind, decimal?[] amounts) =>
        new(key, label, kind, amounts, amounts.Where(a => a.HasValue).Sum(a => a!.Value));

    private static decimal?[] SumPair(decimal?[] a, decimal?[] b)
    {
        var result = new decimal?[13];
        for (var i = 0; i < 13; i++)
        {
            if (a[i] is null && b[i] is null) continue;
            result[i] = (a[i] ?? 0) + (b[i] ?? 0);
        }
        return result;
    }
}
