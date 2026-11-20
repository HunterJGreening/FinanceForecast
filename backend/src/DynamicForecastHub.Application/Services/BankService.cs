using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class BankService(
    IAppDbContext db,
    IAuditService audit,
    ISetupService setupService,
    IFxService fxService) : IBankService
{
    public async Task EnsureDefaultRulesAsync(CancellationToken cancellationToken = default)
    {
        if (await db.BankCategorisationRules.AnyAsync(cancellationToken))
        {
            // Migrate legacy keys on existing rules
            var rules = await db.BankCategorisationRules.ToListAsync(cancellationToken);
            var dirty = false;
            foreach (var rule in rules)
            {
                var migrated = CashflowLineItemCatalog.MigrateLegacyKey(rule.LineItemKey);
                if (migrated != rule.LineItemKey)
                {
                    rule.LineItemKey = migrated;
                    dirty = true;
                }
            }
            if (dirty) await db.SaveChangesAsync(cancellationToken);
            return;
        }

        var defaults = new (string Keyword, string Key, int Order)[]
        {
            ("HARBOUR", "customer_receipts", 10),
            ("BAYSIDE", "customer_receipts", 20),
            ("WICET", "customer_receipts", 25),
            ("PAYROLL", "payroll", 30),
            ("SALARIES", "payroll", 35),
            ("SUPERANN", "super", 40),
            ("SUPER SAL", "super", 41),
            ("ATO", "gst_bas", 50),
            ("TAX OFFICE", "payg", 55),
            ("LOAN", "interest", 60),
            ("RENT", "rent", 70),
            ("CUSHMAN", "rent", 71),
            ("BANKCARD", "amex_visa", 75),
            ("MAXIMS", "vendor_payments", 80),
            ("TEAM GLOBAL", "sundry_payments", 85),
            ("MICROSOFT", "sundry_payments", 86),
            ("TRANSFER", "ignore", 90),
        };
        foreach (var (keyword, key, order) in defaults)
        {
            db.BankCategorisationRules.Add(new BankCategorisationRule
            {
                Keyword = keyword,
                LineItemKey = key,
                SortOrder = order,
                Note = "Default rule (v2.2 workbook)"
            });
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BankRuleDto>> ListRulesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefaultRulesAsync(cancellationToken);
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var labels = SetupService.ParseLabels(setup.LineItemLabelsJson);
        var rules = await db.BankCategorisationRules.AsNoTracking()
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Keyword)
            .ToListAsync(cancellationToken);
        return rules.Select(r => new BankRuleDto(
            r.Id, r.Keyword, r.LineItemKey,
            CashflowLineItemCatalog.Label(r.LineItemKey, labels),
            r.Note, r.SortOrder)).ToList();
    }

    public async Task<BankRuleDto> UpsertRuleAsync(
        UpsertBankRuleRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(request.LineItemKey);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        if (categories.Find(key) is null)
            throw new InvalidOperationException($"Unknown line item '{request.LineItemKey}'.");
        if (string.IsNullOrWhiteSpace(request.Keyword))
            throw new InvalidOperationException("Keyword is required.");

        BankCategorisationRule rule;
        if (request.Id is Guid id)
        {
            rule = await db.BankCategorisationRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                ?? throw new InvalidOperationException("Rule not found.");
            rule.Keyword = request.Keyword.Trim();
            rule.LineItemKey = key;
            rule.Note = request.Note;
            if (request.SortOrder is int so) rule.SortOrder = so;
        }
        else
        {
            var maxOrder = await db.BankCategorisationRules.MaxAsync(r => (int?)r.SortOrder, cancellationToken) ?? 0;
            rule = new BankCategorisationRule
            {
                Keyword = request.Keyword.Trim(),
                LineItemKey = key,
                Note = request.Note,
                SortOrder = request.SortOrder ?? (maxOrder + 10)
            };
            db.BankCategorisationRules.Add(rule);
        }

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "BankRule.Upsert", nameof(BankCategorisationRule), rule.Id,
            new { rule.Keyword, rule.LineItemKey }, cancellationToken);

        var setup = await setupService.GetEntityAsync(cancellationToken);
        return new BankRuleDto(rule.Id, rule.Keyword, rule.LineItemKey,
            CashflowLineItemCatalog.Label(rule.LineItemKey, SetupService.ParseLabels(setup.LineItemLabelsJson)),
            rule.Note, rule.SortOrder);
    }

    public async Task DeleteRuleAsync(Guid id, string actor, CancellationToken cancellationToken = default)
    {
        var rule = await db.BankCategorisationRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (rule is null) return;
        db.BankCategorisationRules.Remove(rule);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "BankRule.Delete", nameof(BankCategorisationRule), id, null, cancellationToken);
    }

    public async Task<IReadOnlyList<BankTransactionDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefaultRulesAsync(cancellationToken);
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var labels = SetupService.ParseLabels(setup.LineItemLabelsJson);
        var rules = await db.BankCategorisationRules.AsNoTracking()
            .OrderBy(r => r.SortOrder).ToListAsync(cancellationToken);
        var txs = await db.BankTransactions.AsNoTracking()
            .OrderByDescending(t => t.Date)
            .ThenBy(t => t.Description)
            .Take(5000)
            .ToListAsync(cancellationToken);

        var result = new List<BankTransactionDto>();
        foreach (var tx in txs)
        {
            var (key, flags, week, ruleRow) = await CategoriseAsync(tx, setup, rules);
            string source;
            if (string.IsNullOrWhiteSpace(tx.CategoryOverride) && flags.Contains("Defaulted"))
                source = "Defaulted – check";
            else if (!string.IsNullOrWhiteSpace(tx.CategoryOverride))
                source = "Manual";
            else
                source = "Rule";

            result.Add(new BankTransactionDto(
                tx.Id, tx.Date, tx.Description, tx.Amount, tx.Reference, tx.CategoryOverride,
                key, CashflowLineItemCatalog.Label(key, labels), week, flags,
                source == "Rule",
                tx.Account, tx.Currency, tx.OriginalAmount, tx.FxRateToAud, source,
                tx.ExtractRow, ruleRow));
        }
        return result;
    }

    public async Task<IReadOnlyList<BankTransactionDto>> ImportAsync(
        IReadOnlyList<ImportBankLineRequest> lines, string actor, CancellationToken cancellationToken = default)
    {
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.Description)) continue;
            db.BankTransactions.Add(new BankTransaction
            {
                Date = line.Date,
                Description = line.Description.Trim(),
                Amount = Math.Round(line.Amount, 2),
                OriginalAmount = Math.Round(line.Amount, 2),
                Currency = "AUD",
                FxRateToAud = 1m,
                Reference = line.Reference,
                CategoryOverride = string.IsNullOrWhiteSpace(line.CategoryOverride)
                    ? null
                    : CashflowLineItemCatalog.MigrateLegacyKey(line.CategoryOverride)
            });
        }
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Bank.Import", nameof(BankTransaction), null,
            new { Count = lines.Count }, cancellationToken);
        return await ListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BankTransactionDto>> ImportExtractAsync(
        IReadOnlyList<ImportBankExtractLineRequest> lines, string actor, CancellationToken cancellationToken = default)
    {
        await fxService.EnsureDefaultsAsync(cancellationToken);
        var row = 0;
        foreach (var line in lines)
        {
            row++;
            if (string.IsNullOrWhiteSpace(line.Narrative)) continue;

            var indicator = NormalizeTransactionIndicator(line.TransactionIndicator);
            decimal signed = indicator switch
            {
                "CR" => Math.Abs(line.AbsoluteAmount),
                "DR" => -Math.Abs(line.AbsoluteAmount),
                _ when line.AbsoluteAmount < 0 => line.AbsoluteAmount,
                _ => -Math.Abs(line.AbsoluteAmount) // workbook treats unknown like DR for bank feeds
            };

            var currency = string.IsNullOrWhiteSpace(line.Currency)
                ? "AUD"
                : line.Currency.Trim().ToUpperInvariant();

            decimal? rate = line.FxRateOverride;
            if (rate is null or <= 0)
                rate = await fxService.GetRateToAudAsync(currency, cancellationToken);

            string? flags = null;
            decimal aud;
            if (rate is null or <= 0)
            {
                flags = "No AUD amount";
                aud = 0;
                rate = null;
            }
            else
            {
                aud = Math.Round(signed * rate.Value, 2);
            }

            var overrideKey = string.IsNullOrWhiteSpace(line.CategoryOverride)
                ? null
                : CashflowLineItemCatalog.KeyFromLabel(line.CategoryOverride)
                  ?? CashflowLineItemCatalog.MigrateLegacyKey(line.CategoryOverride);

            db.BankTransactions.Add(new BankTransaction
            {
                Date = line.TransactionDate,
                Description = line.Narrative.Trim(),
                Amount = aud,
                Reference = line.BankReference?.Trim(),
                CategoryOverride = overrideKey,
                Account = line.Account?.Trim(),
                Currency = currency,
                OriginalAmount = signed,
                FxRateToAud = rate,
                FxRateOverride = line.FxRateOverride,
                TransactionIndicator = indicator,
                ExtractRow = row,
                Flags = flags
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Bank.ImportExtract", nameof(BankTransaction), null,
            new { Count = lines.Count }, cancellationToken);
        return await ListAsync(cancellationToken);
    }

    public async Task<BankTransactionDto> SetOverrideAsync(
        Guid id, string? categoryOverride, string actor, CancellationToken cancellationToken = default)
    {
        var tx = await db.BankTransactions.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Bank transaction not found.");
        tx.CategoryOverride = string.IsNullOrWhiteSpace(categoryOverride)
            ? null
            : CashflowLineItemCatalog.KeyFromLabel(categoryOverride)
              ?? CashflowLineItemCatalog.MigrateLegacyKey(categoryOverride);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Bank.Override", nameof(BankTransaction), id,
            new { tx.CategoryOverride }, cancellationToken);

        var list = await ListAsync(cancellationToken);
        return list.First(t => t.Id == id);
    }

    public async Task ClearAsync(string actor, CancellationToken cancellationToken = default)
    {
        var all = await db.BankTransactions.ToListAsync(cancellationToken);
        db.BankTransactions.RemoveRange(all);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Bank.Clear", nameof(BankTransaction), null,
            new { Count = all.Count }, cancellationToken);
    }

    public Task<(string CategoryKey, string Flags, int? WeekNumber, int? RuleRow)> CategoriseAsync(
        BankTransaction tx,
        ForecastSetup setup,
        IReadOnlyList<BankCategorisationRule> rules)
    {
        string key;
        int? ruleRow = null;
        var flags = new List<string>();
        if (!string.IsNullOrWhiteSpace(tx.Flags))
            flags.AddRange(tx.Flags.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

        if (!string.IsNullOrWhiteSpace(tx.CategoryOverride))
        {
            key = CashflowLineItemCatalog.MigrateLegacyKey(tx.CategoryOverride);
            if (string.IsNullOrWhiteSpace(key) || key == "ignore")
                key = tx.Amount >= 0 ? "other_receipts" : "other_payments";
        }
        else
        {
            BankCategorisationRule? hit = null;
            foreach (var rule in rules.OrderBy(r => r.SortOrder))
            {
                if (string.IsNullOrWhiteSpace(rule.Keyword)) continue;
                if (tx.Description.Contains(rule.Keyword, StringComparison.OrdinalIgnoreCase))
                {
                    hit = rule;
                    break;
                }
            }

            if (hit is not null)
            {
                key = CashflowLineItemCatalog.MigrateLegacyKey(hit.LineItemKey);
                ruleRow = hit.SortOrder;
            }
            else
            {
                key = tx.Amount >= 0 ? "other_receipts" : "other_payments";
                if (!flags.Any(f => f.StartsWith("Defaulted", StringComparison.OrdinalIgnoreCase)))
                    flags.Add("Defaulted – check");
            }
        }

        // Workbook Bank week: INT((date-week1)/7)+1 — do NOT clamp overdue into W1
        int? week = null;
        if (tx.Amount == 0 && flags.Any(f => f.Contains("No AUD", StringComparison.OrdinalIgnoreCase)))
        {
            // keep No AUD flag
        }
        else
        {
            var rawWeek = (tx.Date.DayNumber - setup.Week1Commencing.DayNumber) / 7 + 1;
            if (rawWeek < 1)
            {
                flags.Add("Before week 1");
                week = null;
            }
            else if (rawWeek > 13)
            {
                flags.Add("After week 13");
                week = null;
            }
            else
            {
                week = rawWeek;
            }
        }

        return Task.FromResult((key, string.Join("; ", flags.Distinct()), week, ruleRow));
    }

    /// <summary>
    /// Map bank extract type labels to CR (inflow) / DR (outflow).
    /// Supports CR/DR and common bank wording: Deposit, Payment, Credit, Debit, Withdrawal.
    /// </summary>
    internal static string NormalizeTransactionIndicator(string? raw)
    {
        var s = (raw ?? "").Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(s)) return "";

        if (s is "CR" or "C" or "CREDIT" or "DEPOSIT" or "DEP" or "IN" or "INFLOW" or "RECEIPT")
            return "CR";
        if (s is "DR" or "D" or "DEBIT" or "PAYMENT" or "PAY" or "OUT" or "OUTFLOW"
            or "WITHDRAWAL" or "WITHDRAW" or "WD")
            return "DR";

        if (s.Contains("DEPOSIT", StringComparison.Ordinal) || s.Contains("CREDIT", StringComparison.Ordinal))
            return "CR";
        if (s.Contains("PAYMENT", StringComparison.Ordinal) || s.Contains("DEBIT", StringComparison.Ordinal)
            || s.Contains("WITHDRAW", StringComparison.Ordinal))
            return "DR";

        return s;
    }

    public async Task<BankReconciliationDto> GetReconciliationAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefaultRulesAsync(cancellationToken);
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var rules = await db.BankCategorisationRules.AsNoTracking()
            .OrderBy(r => r.SortOrder).ToListAsync(cancellationToken);
        var txs = await db.BankTransactions.AsNoTracking().ToListAsync(cancellationToken);

        decimal net = 0;
        var defaulted = 0;
        var outside = 0;
        var dup = 0;
        var noAud = 0;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tx in txs)
        {
            var (key, flags, week, _) = await CategoriseAsync(tx, setup, rules);
            if (flags.Contains("Defaulted", StringComparison.OrdinalIgnoreCase)) defaulted++;
            if (flags.Contains("Before week", StringComparison.OrdinalIgnoreCase)
                || flags.Contains("After week", StringComparison.OrdinalIgnoreCase))
                outside++;
            if (flags.Contains("No AUD", StringComparison.OrdinalIgnoreCase)) noAud++;

            var sig = $"{tx.Date:O}|{tx.Description}|{tx.Amount}";
            if (!seen.Add(sig)) dup++;

            if (week is >= 1 and <= 13)
                net += tx.Amount;
            _ = key;
        }

        var calculated = setup.OpeningCash + net;
        var diff = setup.StatementClosingBalance is decimal stmt ? stmt - calculated : (decimal?)null;

        return new BankReconciliationDto(
            setup.OpeningCash,
            Math.Round(net, 2),
            Math.Round(calculated, 2),
            setup.StatementClosingBalance,
            diff is null ? null : Math.Round(diff.Value, 2),
            defaulted,
            outside,
            dup,
            noAud);
    }
}
