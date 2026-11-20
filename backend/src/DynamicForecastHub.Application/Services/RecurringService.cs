using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class RecurringService(IAppDbContext db, IAuditService audit, ISetupService setupService) : IRecurringService
{
    private const string LegacyPlannedKey = "PlannedCashflow.v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<RecurringSheetDto> GetAsync(CancellationToken cancellationToken = default)
    {
        await EnsureMigratedAsync(cancellationToken);
        await EnsureLegacyKeysRewrittenAsync(cancellationToken);
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var amounts = await ListAsync(cancellationToken);
        return new RecurringSheetDto(
            categories.ForecastItems.ToList(),
            amounts.Select(a => new RecurringAmountDto(a.LineItemKey, a.WeekNumber, a.Amount)).ToList(),
            Enumerable.Range(1, 13).Select(setup.WeekCommencing).ToList());
    }

    public async Task<IReadOnlyList<RecurringAmount>> ListAsync(CancellationToken cancellationToken = default)
    {
        await EnsureMigratedAsync(cancellationToken);
        await EnsureLegacyKeysRewrittenAsync(cancellationToken);
        return await db.RecurringAmounts.AsNoTracking()
            .OrderBy(a => a.LineItemKey)
            .ThenBy(a => a.WeekNumber)
            .ToListAsync(cancellationToken);
    }

    public async Task<RecurringSheetDto> SetAsync(
        SetRecurringRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(request.LineItemKey);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var item = categories.Find(key)
            ?? throw new InvalidOperationException($"Unknown line item '{request.LineItemKey}'.");
        if (item.BankOnly || item.Hidden)
            throw new InvalidOperationException("That category cannot be set on Recurring.");
        if (request.Amount < 0)
            throw new InvalidOperationException("Amount cannot be negative.");

        if (request.RepeatWeekly)
        {
            var existing = await db.RecurringAmounts
                .Where(a => a.LineItemKey == key)
                .ToListAsync(cancellationToken);
            db.RecurringAmounts.RemoveRange(existing);
            if (request.Amount > 0)
            {
                for (var week = 1; week <= 13; week++)
                {
                    db.RecurringAmounts.Add(new RecurringAmount
                    {
                        LineItemKey = key,
                        WeekNumber = week,
                        Amount = Math.Round(request.Amount, 2)
                    });
                }
            }
        }
        else
        {
            var week = request.Week
                ?? throw new InvalidOperationException("Week (1–13) is required unless repeatWeekly is true.");
            if (week is < 1 or > 13)
                throw new InvalidOperationException("Week must be between 1 and 13.");

            var row = await db.RecurringAmounts
                .FirstOrDefaultAsync(a => a.LineItemKey == key && a.WeekNumber == week, cancellationToken);
            if (request.Amount == 0)
            {
                if (row is not null) db.RecurringAmounts.Remove(row);
            }
            else if (row is null)
            {
                db.RecurringAmounts.Add(new RecurringAmount
                {
                    LineItemKey = key,
                    WeekNumber = week,
                    Amount = Math.Round(request.Amount, 2)
                });
            }
            else
            {
                row.Amount = Math.Round(request.Amount, 2);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await SyncLatestRunAsync(key, cancellationToken);
        await audit.WriteAsync(actor, "Recurring.Set", "RecurringAmount", null,
            new { key, request.Amount, request.Week, request.RepeatWeekly }, cancellationToken);

        return await GetAsync(cancellationToken);
    }

    public async Task AddLinesForScenarioAsync(
        ForecastRun run,
        ForecastScenario scenario,
        ForecastSetup setup,
        CancellationToken cancellationToken = default)
    {
        var amounts = await ListAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var expenseLoad = ScenarioExpenseLoad(scenario);
        foreach (var amount in amounts)
        {
            if (amount.Amount <= 0) continue;
            var item = categories.Find(amount.LineItemKey);
            if (item is null || item.BankOnly || item.Hidden) continue;

            var scaled = Math.Round(
                amount.Amount * (item.Flow == ForecastFlow.Outflow ? expenseLoad : 1m), 2);
            run.Lines.Add(MakeLine(run.Id, setup, amount.WeekNumber, scenario, item, scaled));
        }
    }

    private async Task SyncLatestRunAsync(string lineItemKey, CancellationToken cancellationToken)
    {
        var run = await db.ForecastRuns.OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (run is null) return;

        var setup = await setupService.GetEntityAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var invoice = CashflowLineItemCatalog.InvoiceNumber(lineItemKey);
        var existing = await db.ForecastLines
            .Where(l => l.ForecastRunId == run.Id && l.InvoiceNumber == invoice)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0)
            db.ForecastLines.RemoveRange(existing);

        var amounts = await db.RecurringAmounts.AsNoTracking()
            .Where(a => a.LineItemKey == lineItemKey)
            .ToListAsync(cancellationToken);
        var item = categories.Find(lineItemKey);
        if (item is null || item.Hidden) return;

        foreach (var scenario in Enum.GetValues<ForecastScenario>())
        {
            var expenseLoad = ScenarioExpenseLoad(scenario);
            foreach (var amount in amounts)
            {
                var scaled = Math.Round(
                    amount.Amount * (item.Flow == ForecastFlow.Outflow ? expenseLoad : 1m), 2);
                db.ForecastLines.Add(MakeLine(run.Id, setup, amount.WeekNumber, scenario, item, scaled));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureMigratedAsync(CancellationToken cancellationToken)
    {
        if (await db.RecurringAmounts.AnyAsync(cancellationToken)) return;

        var legacy = await db.AppSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == LegacyPlannedKey, cancellationToken);
        if (legacy is null || string.IsNullOrWhiteSpace(legacy.Value))
        {
            // Do not seed demo payroll — empty planned cash until the user enters amounts.
            return;
        }

        try
        {
            var store = JsonSerializer.Deserialize<LegacyStore>(legacy.Value, JsonOptions);
            if (store?.Amounts is null) return;

            var merged = new Dictionary<(string Key, int Week), decimal>();
            foreach (var a in store.Amounts)
            {
                var key = CashflowLineItemCatalog.MigrateLegacyKey(a.CategoryKey);
                if (CashflowLineItemCatalog.Find(key) is null || key == "ignore") continue;
                var tuple = (key, a.Week);
                merged[tuple] = merged.GetValueOrDefault(tuple) + a.Amount;
            }

            foreach (var ((key, week), amount) in merged)
            {
                if (amount <= 0) continue;
                db.RecurringAmounts.Add(new RecurringAmount
                {
                    LineItemKey = key,
                    WeekNumber = week,
                    Amount = Math.Round(amount, 2)
                });
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // ignore corrupt legacy store
        }
    }

    /// <summary>
    /// Rewrite stored legacy keys (e.g. tax_bas → gst_bas). When both exist for a week,
    /// keep the canonical row and drop the orphan so GST/BAS is not double-counted.
    /// </summary>
    private async Task EnsureLegacyKeysRewrittenAsync(CancellationToken cancellationToken)
    {
        var rows = await db.RecurringAmounts.ToListAsync(cancellationToken);
        var dirty = false;
        var touchedCanonical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var legacyInvoices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows.ToList())
        {
            var canonical = CashflowLineItemCatalog.MigrateLegacyKey(row.LineItemKey);
            if (string.Equals(canonical, row.LineItemKey, StringComparison.OrdinalIgnoreCase))
                continue;

            // Raw invoice before migrate (InvoiceNumber() remaps tax_bas → REC-GST_BAS).
            legacyInvoices.Add(
                $"{CashflowLineItemCatalog.InvoicePrefix}{row.LineItemKey.Trim().ToUpperInvariant()}");
            touchedCanonical.Add(canonical);

            var existing = rows.FirstOrDefault(a =>
                a.Id != row.Id
                && string.Equals(a.LineItemKey, canonical, StringComparison.OrdinalIgnoreCase)
                && a.WeekNumber == row.WeekNumber);

            if (existing is not null)
            {
                // Canonical already typed — drop stale legacy (e.g. old tax_bas $100k vs gst_bas $1k).
                db.RecurringAmounts.Remove(row);
                rows.Remove(row);
            }
            else
            {
                row.LineItemKey = canonical;
            }

            dirty = true;
        }

        if (!dirty) return;

        await db.SaveChangesAsync(cancellationToken);

        // Remove orphaned REC-TAX_BAS (etc.) lines left on the latest run.
        if (legacyInvoices.Count > 0)
        {
            var run = await db.ForecastRuns.OrderByDescending(r => r.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (run is not null)
            {
                var orphans = await db.ForecastLines
                    .Where(l => l.ForecastRunId == run.Id && legacyInvoices.Contains(l.InvoiceNumber))
                    .ToListAsync(cancellationToken);
                if (orphans.Count > 0)
                {
                    db.ForecastLines.RemoveRange(orphans);
                    await db.SaveChangesAsync(cancellationToken);
                }
            }
        }

        foreach (var key in touchedCanonical)
            await SyncLatestRunAsync(key, cancellationToken);
    }

    private static decimal ScenarioExpenseLoad(ForecastScenario scenario) => 1.00m;

    private static ForecastLine MakeLine(
        Guid runId, ForecastSetup setup, int week, ForecastScenario scenario,
        CashflowLineItemDto item, decimal amount) =>
        new()
        {
            ForecastRunId = runId,
            WeekNumber = week,
            HorizonDays = week * 7,
            PeriodEnd = setup.WeekCommencing(week).AddDays(6),
            Category = item.Flow == ForecastFlow.Inflow ? ForecastCategory.Revenue : ForecastCategory.Expense,
            Scenario = scenario,
            Flow = item.Flow,
            Amount = amount,
            PartyName = $"{item.DefaultLabel} (recurring)",
            InvoiceNumber = CashflowLineItemCatalog.InvoiceNumber(item.Key),
            Label = $"{item.DefaultLabel} · W{week}",
            Explanation = "Block B planned cash (typed) — not Base A",
            SourceType = "Recurring",
            SourceId = null
        };

    private sealed class LegacyStore
    {
        public List<LegacyAmount> Amounts { get; set; } = [];
    }

    private sealed record LegacyAmount(string CategoryKey, int Week, decimal Amount);
}
