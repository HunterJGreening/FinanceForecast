using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicForecastHub.Application.Services;

public sealed class SetupService(IAppDbContext db, IAuditService audit, IServiceProvider services) : ISetupService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private const string CustomLineItemsKey = "cashflow.custom_line_items";
    private const string HiddenLineItemsKey = "cashflow.hidden_line_items";

    public async Task<ForecastSetup> GetEntityAsync(CancellationToken cancellationToken = default)
    {
        var setup = await db.ForecastSetups.FirstOrDefaultAsync(cancellationToken);
        if (setup is not null)
        {
            // Legacy seed used ApLagDays=0; workbook Setup!B10 default is 45.
            if (setup.ApLagDays == 0)
            {
                setup.ApLagDays = 45;
                setup.UpdatedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
            return setup;
        }

        setup = new ForecastSetup { ApLagDays = 45 };
        var legacy = await db.AppSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == "OpeningCash", cancellationToken);
        if (legacy is not null && decimal.TryParse(legacy.Value, out var opening))
            setup.OpeningCash = opening;

        db.ForecastSetups.Add(setup);
        await db.SaveChangesAsync(cancellationToken);
        return setup;
    }

    public async Task<ForecastSetupDto> GetAsync(CancellationToken cancellationToken = default)
    {
        await EnsureWindowAsync(cancellationToken);
        var setup = await GetEntityAsync(cancellationToken);
        return await ToDtoAsync(setup, cancellationToken);
    }

    public async Task<ForecastSetupDto> UpdateAsync(
        UpdateForecastSetupRequest request, string actor, CancellationToken cancellationToken = default)
    {
        await EnsureWindowAsync(cancellationToken);
        var setup = await GetEntityAsync(cancellationToken);
        // Week1 is auto-managed — ignore client attempts to set it.

        if (request.BusinessName is not null) setup.BusinessName = request.BusinessName.Trim();
        if (request.Currency is not null) setup.Currency = request.Currency.Trim();
        if (request.OpeningCash is decimal oc) setup.OpeningCash = oc;
        if (request.MinimumCashBuffer is decimal buf) setup.MinimumCashBuffer = buf;
        if (request.LastClosedWeek is int closed)
        {
            if (closed is < 0 or > 13)
                throw new InvalidOperationException("Last closed week must be between 0 and 13.");
            setup.LastClosedWeek = closed;
        }
        if (request.ArLagDays is int arLag) setup.ArLagDays = arLag;
        if (request.ApLagDays is int apLag) setup.ApLagDays = apLag;
        if (request.LineItemLabels is not null)
        {
            var labels = request.LineItemLabels
                .Where(kv => !CashflowLineItemCatalog.IsRequiredKey(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
            setup.LineItemLabelsJson = JsonSerializer.Serialize(labels, JsonOptions);
        }
        if (request.StatementClosingBalance is decimal stmt)
            setup.StatementClosingBalance = stmt;
        if (request.CustomLineItems is not null)
            await SaveJsonSettingAsync(CustomLineItemsKey, request.CustomLineItems, cancellationToken);
        if (request.HiddenLineItemKeys is not null)
        {
            var cleaned = request.HiddenLineItemKeys
                .Select(CashflowLineItemCatalog.MigrateLegacyKey)
                .Where(k => !CashflowLineItemCatalog.IsRequiredKey(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            await SaveJsonSettingAsync(HiddenLineItemsKey, cleaned, cancellationToken);
        }

        setup.UpdatedAt = DateTimeOffset.UtcNow;

        var openingSetting = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == "OpeningCash", cancellationToken);
        var openingJson = setup.OpeningCash.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (openingSetting is null)
            db.AppSettings.Add(new AppSetting { Key = "OpeningCash", Value = openingJson });
        else
            openingSetting.Value = openingJson;

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Setup.Update", nameof(ForecastSetup), setup.Id,
            new { setup.BusinessName, setup.Week1Commencing, setup.OpeningCash, setup.LastClosedWeek, setup.ApLagDays },
            cancellationToken);

        return await ToDtoAsync(setup, cancellationToken);
    }

    private async Task<ForecastSetupDto> ToDtoAsync(ForecastSetup setup, CancellationToken cancellationToken)
    {
        var labels = ParseLabels(setup.LineItemLabelsJson);
        var weeks = Enumerable.Range(1, 13).Select(setup.WeekCommencing).ToList();
        var isMonday = (int)setup.Week1Commencing.DayOfWeek == 1;

        var activeAdj = await db.ManualAdjustments.AsNoTracking()
            .CountAsync(a => a.Status == "Active", cancellationToken);
        var outside = await db.ManualAdjustments.AsNoTracking()
            .CountAsync(a => a.Status == "Active" && (a.WeekNumber < 1 || a.WeekNumber > 13), cancellationToken);
        var locked = await db.ForecastSnapshots.AsNoTracking().CountAsync(cancellationToken);

        var (arCheck, apCheck) = await BuildReconcileChecksAsync(setup, cancellationToken);
        var (bankDefaulted, bankOutside, bankDup, bankDiff) = await BuildBankQaAsync(setup, cancellationToken);
        var (lowestClose, weeksBelow) = await BuildRollingCashStatsAsync(setup, cancellationToken);

        var health = new SetupHealthDto(
            isMonday ? "OK" : "Not a Monday",
            activeAdj,
            outside,
            lowestClose,
            weeksBelow,
            locked,
            arCheck,
            apCheck,
            bankDefaulted,
            bankOutside,
            bankDup,
            bankDiff);

        var custom = await LoadCustomLineItemsAsync(cancellationToken);
        var hidden = await LoadHiddenLineItemKeysAsync(cancellationToken);
        var categories = CashflowLineItemCatalog.BuildSet(custom, hidden);

        return new ForecastSetupDto(
            setup.BusinessName,
            setup.Currency,
            setup.Week1Commencing,
            isMonday,
            setup.OpeningCash,
            setup.MinimumCashBuffer,
            setup.LastClosedWeek,
            setup.ArLagDays,
            setup.ApLagDays,
            labels,
            categories.All,
            weeks,
            setup.StatementClosingBalance,
            health,
            custom,
            hidden);
    }

    public async Task<CashflowCategorySet> GetCategorySetAsync(CancellationToken cancellationToken = default)
    {
        var custom = await LoadCustomLineItemsAsync(cancellationToken);
        var hidden = await LoadHiddenLineItemKeysAsync(cancellationToken);
        return CashflowLineItemCatalog.BuildSet(custom, hidden);
    }

    private async Task<IReadOnlyList<CustomCashflowLineItemDto>> LoadCustomLineItemsAsync(
        CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == CustomLineItemsKey, cancellationToken);
        if (row is null || string.IsNullOrWhiteSpace(row.Value))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<CustomCashflowLineItemDto>>(row.Value, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private async Task<IReadOnlyList<string>> LoadHiddenLineItemKeysAsync(CancellationToken cancellationToken)
    {
        var row = await db.AppSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == HiddenLineItemsKey, cancellationToken);
        if (row is null || string.IsNullOrWhiteSpace(row.Value))
            return [];
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(row.Value, JsonOptions) ?? [];
            return list
                .Where(k => !CashflowLineItemCatalog.IsRequiredKey(k))
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    private async Task SaveJsonSettingAsync<T>(string key, T value, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        var row = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (row is null)
            db.AppSettings.Add(new AppSetting { Key = key, Value = json });
        else
            row.Value = json;
    }

    private async Task<(string? Ar, string? Ap)> BuildReconcileChecksAsync(
        ForecastSetup setup, CancellationToken cancellationToken)
    {
        try
        {
            var arItems = await db.ArOpenItems.AsNoTracking().ToListAsync(cancellationToken);
            var arOv = (await db.ArOverrides.AsNoTracking().ToListAsync(cancellationToken))
                .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
            decimal arReport = arItems.Sum(i => i.RemainingAmount);
            decimal arFc = 0, arBeyond = 0, arEx = 0;
            foreach (var item in arItems)
            {
                arOv.TryGetValue(item.InvoiceNumber, out var ov);
                if (ov?.IncludeStatus == "Exclude") { arEx += item.RemainingAmount; continue; }
                var cash = ov?.ExpectedReceiptDate ?? item.DueDate.AddDays(setup.ArLagDays);
                if (cash < setup.Week1Commencing) cash = setup.Week1Commencing;
                var week = setup.WeekForCashDate(cash);
                if (week is null) arBeyond += item.RemainingAmount;
                else arFc += item.RemainingAmount;
            }
            var arCheck = Math.Abs(arReport - arFc - arBeyond - arEx) < 0.5m ? "OK" : "CHECK AR";

            var apItems = await db.ApOpenItems.AsNoTracking().ToListAsync(cancellationToken);
            var apOv = (await db.ApOverrides.AsNoTracking().ToListAsync(cancellationToken))
                .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
            decimal apReport = apItems.Sum(i => i.OutstandingAud ?? i.RemainingAmount);
            decimal apFc = 0, apBeyond = 0, apHold = 0;
            foreach (var item in apItems)
            {
                var aud = item.OutstandingAud ?? item.RemainingAmount;
                apOv.TryGetValue(item.InvoiceNumber, out var ov);
                if (ov?.PayStatus == "Hold") { apHold += aud; continue; }
                var cash = ov?.PayDate ?? item.DueDate.AddDays(setup.ApLagDays);
                if (cash < setup.Week1Commencing) cash = setup.Week1Commencing;
                var week = setup.WeekForCashDate(cash);
                if (week is null) apBeyond += aud;
                else apFc += aud;
            }
            var apCheck = Math.Abs(apReport - apFc - apBeyond - apHold) < 0.5m ? "OK" : "CHECK AP";
            return (arCheck, apCheck);
        }
        catch
        {
            return (null, null);
        }
    }

    private async Task<(int Defaulted, int Outside, int Dup, decimal? Diff)> BuildBankQaAsync(
        ForecastSetup setup, CancellationToken cancellationToken)
    {
        try
        {
            var txs = await db.BankTransactions.AsNoTracking().ToListAsync(cancellationToken);
            var rules = await db.BankCategorisationRules.AsNoTracking()
                .OrderBy(r => r.SortOrder).ToListAsync(cancellationToken);
            var defaulted = 0;
            var outside = 0;
            var dup = 0;
            decimal net = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var tx in txs)
            {
                var rawWeek = (tx.Date.DayNumber - setup.Week1Commencing.DayNumber) / 7 + 1;
                if (rawWeek < 1 || rawWeek > 13) outside++;
                else net += tx.Amount;

                if (string.IsNullOrWhiteSpace(tx.CategoryOverride))
                {
                    var hit = rules.FirstOrDefault(r =>
                        !string.IsNullOrWhiteSpace(r.Keyword)
                        && tx.Description.Contains(r.Keyword, StringComparison.OrdinalIgnoreCase));
                    if (hit is null) defaulted++;
                }

                if (tx.Flags?.Contains("No AUD", StringComparison.OrdinalIgnoreCase) == true
                    || (tx.OriginalAmount is not null && tx.FxRateToAud is null && tx.Amount == 0))
                {
                    // counted via outside/defaulted panels; keep recon focused
                }

                var sig = $"{tx.Date:O}|{tx.Description}|{tx.Amount}";
                if (!seen.Add(sig)) dup++;
            }

            var calculated = setup.OpeningCash + net;
            decimal? diff = setup.StatementClosingBalance is decimal stmt
                ? Math.Round(stmt - calculated, 2)
                : null;
            return (defaulted, outside, dup, diff);
        }
        catch
        {
            return (0, 0, 0, null);
        }
    }

    private async Task<(decimal? Lowest, int? Below)> BuildRollingCashStatsAsync(
        ForecastSetup setup, CancellationToken cancellationToken)
    {
        try
        {
            var run = await db.ForecastRuns.AsNoTracking()
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (run is null) return (null, null);

            var cashLines = await db.ForecastLines.AsNoTracking()
                .Where(l => l.ForecastRunId == run.Id
                            && l.Scenario == ForecastScenario.Expected
                            && l.Flow == ForecastFlow.Cash)
                .OrderBy(l => l.WeekNumber)
                .ToListAsync(cancellationToken);
            if (cashLines.Count == 0) return (null, null);

            var lowest = cashLines.Min(l => l.Amount);
            var below = cashLines.Count(l => l.Amount < setup.MinimumCashBuffer);
            return (lowest, below);
        }
        catch
        {
            return (null, null);
        }
    }

    public static Dictionary<string, string> ParseLabels(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions)
                   ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }

    private async Task EnsureWindowAsync(CancellationToken cancellationToken)
    {
        var roll = services.GetRequiredService<IWeekWindowRollService>();
        await roll.EnsureWindowCurrentAsync("system.roll", rebuildForecast: false, cancellationToken);
    }
}
