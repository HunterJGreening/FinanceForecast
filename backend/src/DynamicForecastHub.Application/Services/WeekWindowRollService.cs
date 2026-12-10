using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicForecastHub.Application.Services;

public sealed class WeekWindowRollService(
    IAppDbContext db,
    IAuditService audit,
    IBankService bankService,
    ISetupService setupService,
    IServiceProvider services) : IWeekWindowRollService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeZoneInfo SydneyTz = ResolveSydney();

    public async Task<int> EnsureWindowCurrentAsync(
        string actor = "system.roll",
        bool rebuildForecast = true,
        CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var todayMonday = ForecastSetup.AlignToMonday(TodayInSydney());
        var rolls = 0;

        while (setup.Week1Commencing < todayMonday)
        {
            await RollOneWeekAsync(setup, actor, cancellationToken);
            rolls++;
            setup = await setupService.GetEntityAsync(cancellationToken);
        }

        if (rolls > 0 && rebuildForecast)
        {
            var engine = services.GetRequiredService<IForecastEngine>();
            await engine.RunAsync(actor, cancellationToken);
        }

        return rolls;
    }

    private async Task RollOneWeekAsync(
        ForecastSetup setup, string actor, CancellationToken cancellationToken)
    {
        var fromMonday = setup.Week1Commencing;
        var toMonday = fromMonday.AddDays(7);
        var priorClosed = Math.Max(setup.LastClosedWeek, 1);

        var (amounts, opening, closing, net) = await CaptureWeek1Async(setup, cancellationToken);

        // Persist archive first (idempotent) so a mid-shift SaveChanges cannot
        // leave a pending FinanceHistoryWeek insert that conflicts on retry.
        await ArchiveWeekIfMissingAsync(fromMonday, opening, closing, net, amounts, actor, cancellationToken);

        setup.OpeningCash = closing;
        setup.LastClosedWeek = Math.Max(0, priorClosed - 1);

        await ShiftWeekIndexedRowsAsync(fromMonday, cancellationToken);

        setup.Week1Commencing = toMonday;
        setup.UpdatedAt = DateTimeOffset.UtcNow;

        var openingSetting = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == "OpeningCash", cancellationToken);
        var openingJson = setup.OpeningCash.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (openingSetting is null)
            db.AppSettings.Add(new AppSetting { Key = "OpeningCash", Value = openingJson });
        else
            openingSetting.Value = openingJson;

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            actor,
            "WeekWindow.Roll",
            nameof(ForecastSetup),
            setup.Id,
            new { fromMonday, toMonday, opening, closing, net, lastClosedWeek = setup.LastClosedWeek },
            cancellationToken);
    }

    private async Task ArchiveWeekIfMissingAsync(
        DateOnly weekCommencing,
        decimal opening,
        decimal closing,
        decimal net,
        Dictionary<string, decimal> amounts,
        string actor,
        CancellationToken cancellationToken)
    {
        var exists = await db.FinanceHistoryWeeks
            .AsNoTracking()
            .AnyAsync(h => h.WeekCommencing == weekCommencing, cancellationToken);
        if (exists)
            return;

        db.FinanceHistoryWeeks.Add(new FinanceHistoryWeek
        {
            WeekCommencing = weekCommencing,
            OpeningCash = opening,
            ClosingCash = closing,
            NetCash = net,
            AmountsJson = JsonSerializer.Serialize(amounts, JsonOptions),
            Source = "auto_roll",
            ClosedAt = DateTimeOffset.UtcNow,
            ClosedBy = actor,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Concurrent roll already archived this Monday — clear pending insert and continue.
            if (db is not DbContext ctx)
                throw;

            foreach (var entry in ctx.ChangeTracker.Entries<FinanceHistoryWeek>()
                         .Where(e => e.State == EntityState.Added && e.Entity.WeekCommencing == weekCommencing)
                         .ToList())
            {
                entry.State = EntityState.Detached;
            }

            var stillMissing = !await db.FinanceHistoryWeeks
                .AsNoTracking()
                .AnyAsync(h => h.WeekCommencing == weekCommencing, cancellationToken);
            if (stillMissing)
                throw;
        }
    }

    private async Task<(Dictionary<string, decimal> Amounts, decimal Opening, decimal Closing, decimal Net)>
        CaptureWeek1Async(ForecastSetup setup, CancellationToken cancellationToken)
    {
        await bankService.EnsureDefaultRulesAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var rules = await db.BankCategorisationRules.AsNoTracking()
            .OrderBy(r => r.SortOrder).ToListAsync(cancellationToken);
        var txs = await db.BankTransactions.AsNoTracking().ToListAsync(cancellationToken);

        var byCat = categories.ForecastKeys.ToDictionary(k => k, _ => 0m, StringComparer.OrdinalIgnoreCase);
        foreach (var tx in txs)
        {
            var (key, _, week, _) = await bankService.CategoriseAsync(tx, setup, rules);
            if (week != 1 || key == "ignore") continue;
            if (byCat.ContainsKey(key))
                byCat[key] += tx.Amount;
        }

        var opening = setup.OpeningCash;
        var receipts = Math.Round(categories.ReceiptKeys.Sum(k => byCat.GetValueOrDefault(k)), 2);
        var payments = Math.Round(categories.PaymentKeys.Sum(k => -byCat.GetValueOrDefault(k)), 2);
        var net = receipts - payments;
        var closing = Math.Round(opening + net, 2);

        var amounts = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["opening"] = opening,
            ["total_receipts"] = receipts,
            ["total_payments"] = payments,
            ["net"] = net,
            ["closing"] = closing,
        };
        foreach (var key in categories.ReceiptKeys)
            amounts[key] = Math.Round(byCat.GetValueOrDefault(key), 2);
        foreach (var key in categories.PaymentKeys)
            amounts[key] = Math.Round(-byCat.GetValueOrDefault(key), 2);

        return (amounts, opening, closing, net);
    }

    private async Task ShiftWeekIndexedRowsAsync(DateOnly fromMonday, CancellationToken cancellationToken)
    {
        var recurring = await db.RecurringAmounts.ToListAsync(cancellationToken);
        db.RecurringAmounts.RemoveRange(recurring);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var r in recurring.Where(x => x.WeekNumber is >= 2 and <= 13))
        {
            db.RecurringAmounts.Add(new RecurringAmount
            {
                LineItemKey = r.LineItemKey,
                WeekNumber = r.WeekNumber - 1,
                Amount = r.Amount,
            });
        }

        var manuals = await db.ManualAdjustments.ToListAsync(cancellationToken);
        db.ManualAdjustments.RemoveRange(manuals);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var m in manuals.Where(x => x.WeekNumber is >= 2 and <= 13))
        {
            db.ManualAdjustments.Add(new ManualAdjustment
            {
                LoggedDate = m.LoggedDate,
                WeekNumber = m.WeekNumber - 1,
                LineItemKey = m.LineItemKey,
                Amount = m.Amount,
                Reason = m.Reason,
                Status = m.Status,
                LoggedBy = m.LoggedBy,
                CreatedAt = m.CreatedAt,
            });
        }

        var snaps = await db.ForecastSnapshots.ToListAsync(cancellationToken);
        db.ForecastSnapshots.RemoveRange(snaps);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var s in snaps.Where(x => x.WeekNumber is >= 2 and <= 13))
        {
            db.ForecastSnapshots.Add(new ForecastSnapshot
            {
                WeekNumber = s.WeekNumber - 1,
                WeekCommencing = fromMonday.AddDays((s.WeekNumber - 2) * 7),
                AmountsJson = s.AmountsJson,
                LockedAt = s.LockedAt,
                LockedBy = s.LockedBy,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static DateOnly TodayInSydney()
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, SydneyTz);
        return DateOnly.FromDateTime(local.Date);
    }

    private static TimeZoneInfo ResolveSydney()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Australia/Sydney"); }
        catch (TimeZoneNotFoundException)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("AUS Eastern Standard Time"); }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.Local;
            }
        }
    }
}
