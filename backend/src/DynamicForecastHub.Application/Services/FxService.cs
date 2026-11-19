using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class FxService(IAppDbContext db, IAuditService audit) : IFxService
{
    private static readonly (string Currency, decimal Rate)[] DefaultRates =
    [
        ("AUD", 1m),
        ("USD", 1.5m),
        ("EUR", 1.64m),
        ("JPY", 0.0094m), // workbook sample used 106.48 JPY per AUD inverted? Bank S19=106.48 means 1 JPY = ? 
        // Workbook note: "1 unit of currency = ? AUD". S19 JPY=106.48 would mean 1 JPY = 106.48 AUD which is wrong.
        // Looking at Bank!R19='JPY' S19=106.48 — that is likely AUD per 100? Or inverted (JPY per AUD).
        // Setup comment: "Rate to AUD". Frankfurter returns AUD per 1 CCY.
        // Sample Motium FX=1.5 for USD matches S17. For JPY, 1/106.48 ≈ 0.00939 AUD per JPY if S19 is JPY per AUD.
        // Keep workbook literal for JPY as rate-to-AUD if user typed 106.48 incorrectly; Motium uses USD.
        // Use 1/106.48 so 1 JPY ≈ 0.00939 AUD (standard interpretation when table says "to AUD" but value looks like JPY/AUD).
    ];

    public async Task EnsureDefaultsAsync(CancellationToken cancellationToken = default)
    {
        if (!await db.FxRates.AnyAsync(cancellationToken))
        {
            db.FxRates.Add(new FxRate { Currency = "AUD", RateToAud = 1m, SourceNote = "Base" });
            db.FxRates.Add(new FxRate { Currency = "USD", RateToAud = 1.5m, SourceNote = "Workbook default" });
            db.FxRates.Add(new FxRate { Currency = "EUR", RateToAud = 1.64m, SourceNote = "Workbook default" });
            // Workbook cell shows 106.48 — treat as JPY per 1 AUD → AUD per JPY = 1/106.48
            db.FxRates.Add(new FxRate { Currency = "JPY", RateToAud = Math.Round(1m / 106.48m, 6), SourceNote = "Workbook default (1/106.48)" });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (!await db.SupplierCurrencyRules.AnyAsync(cancellationToken))
        {
            var seeds = new (string Name, string Ccy)[]
            {
                ("Lenhardt", "EUR"),
                ("Global Validity Corporation", "USD"),
                ("Motium", "USD"),
                ("Step Global", "USD"),
                ("Topcon Positioning Systems, Inc USA", "USD"),
                ("Pelion, Inc", "USD"),
                ("Amphenol RF", "USD"),
                ("Sinbon Electronics Co. Ltd", "USD"),
                ("Satel OY", "USD"),
                ("Komatsu Ltd. ICTS Development Center", "JPY"),
            };
            foreach (var (name, ccy) in seeds)
            {
                db.SupplierCurrencyRules.Add(new SupplierCurrencyRule
                {
                    SupplierName = name,
                    Currency = ccy,
                    Note = "Workbook sample"
                });
            }
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<FxRateDto>> ListRatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        return await db.FxRates.AsNoTracking()
            .OrderBy(r => r.Currency)
            .Select(r => new FxRateDto(r.Id, r.Currency, r.RateToAud, r.UpdatedAt, r.SourceNote))
            .ToListAsync(cancellationToken);
    }

    public async Task<FxRateDto> UpsertRateAsync(
        UpsertFxRateRequest request, string actor, CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var ccy = request.Currency.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(ccy))
            throw new InvalidOperationException("Currency is required.");
        if (request.RateToAud <= 0)
            throw new InvalidOperationException("Rate to AUD must be positive.");

        FxRate row;
        if (request.Id is Guid id)
        {
            row = await db.FxRates.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                ?? throw new InvalidOperationException("FX rate not found.");
        }
        else
        {
            row = await db.FxRates.FirstOrDefaultAsync(r => r.Currency == ccy, cancellationToken)
                  ?? new FxRate { Currency = ccy };
            if (row.Id == Guid.Empty || !await db.FxRates.AnyAsync(r => r.Id == row.Id, cancellationToken))
                db.FxRates.Add(row);
        }

        row.Currency = ccy;
        row.RateToAud = Math.Round(request.RateToAud, 6);
        row.SourceNote = request.SourceNote;
        row.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "FxRate.Upsert", nameof(FxRate), row.Id,
            new { row.Currency, row.RateToAud }, cancellationToken);
        return new FxRateDto(row.Id, row.Currency, row.RateToAud, row.UpdatedAt, row.SourceNote);
    }

    public async Task<IReadOnlyList<SupplierCurrencyRuleDto>> ListSupplierCurrenciesAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        return await db.SupplierCurrencyRules.AsNoTracking()
            .OrderBy(r => r.SupplierName)
            .Select(r => new SupplierCurrencyRuleDto(r.Id, r.SupplierName, r.Currency, r.Note))
            .ToListAsync(cancellationToken);
    }

    public async Task<SupplierCurrencyRuleDto> UpsertSupplierCurrencyAsync(
        UpsertSupplierCurrencyRequest request, string actor, CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var name = request.SupplierName.Trim();
        var ccy = request.Currency.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Supplier name is required.");
        if (string.IsNullOrWhiteSpace(ccy)) throw new InvalidOperationException("Currency is required.");

        SupplierCurrencyRule row;
        if (request.Id is Guid id)
        {
            row = await db.SupplierCurrencyRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
                ?? throw new InvalidOperationException("Supplier currency rule not found.");
        }
        else
        {
            row = await db.SupplierCurrencyRules.FirstOrDefaultAsync(
                      r => r.SupplierName == name, cancellationToken)
                  ?? new SupplierCurrencyRule();
            if (row.Id == default || !await db.SupplierCurrencyRules.AnyAsync(r => r.Id == row.Id, cancellationToken))
            {
                row = new SupplierCurrencyRule();
                db.SupplierCurrencyRules.Add(row);
            }
        }

        row.SupplierName = name;
        row.Currency = ccy;
        row.Note = request.Note;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "SupplierCurrency.Upsert", nameof(SupplierCurrencyRule), row.Id,
            new { row.SupplierName, row.Currency }, cancellationToken);
        return new SupplierCurrencyRuleDto(row.Id, row.SupplierName, row.Currency, row.Note);
    }

    public async Task DeleteSupplierCurrencyAsync(Guid id, string actor, CancellationToken cancellationToken = default)
    {
        var row = await db.SupplierCurrencyRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (row is null) return;
        db.SupplierCurrencyRules.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "SupplierCurrency.Delete", nameof(SupplierCurrencyRule), id, null, cancellationToken);
    }

    public async Task<decimal?> GetRateToAudAsync(string currency, CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var ccy = currency.Trim().ToUpperInvariant();
        if (ccy is "" or "AUD") return 1m;
        var row = await db.FxRates.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Currency == ccy, cancellationToken);
        return row?.RateToAud;
    }

    public async Task<string?> GetSupplierCurrencyAsync(string supplierName, CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(supplierName)) return null;
        var row = await db.SupplierCurrencyRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.SupplierName == supplierName.Trim(), cancellationToken);
        return row?.Currency;
    }

    public async Task<(decimal? AudAmount, string? Currency, decimal? Rate, string Status)> ConvertToAudAsync(
        string? supplierName, decimal remainingAmount, CancellationToken cancellationToken = default)
    {
        var currency = await GetSupplierCurrencyAsync(supplierName ?? "", cancellationToken);
        if (string.IsNullOrWhiteSpace(currency) || currency.Equals("AUD", StringComparison.OrdinalIgnoreCase))
            return (remainingAmount, currency ?? "AUD", 1m, "AUD");

        var rate = await GetRateToAudAsync(currency, cancellationToken);
        if (rate is null or <= 0)
            return (remainingAmount, currency, null, "MISSING FX RATE");

        return (Math.Round(remainingAmount * rate.Value, 2), currency, rate, "FX CONVERTED");
    }

    public async Task<(decimal? AudAmount, string? Currency, decimal? Rate, string Status)> ConvertCurrencyToAudAsync(
        string? currency, decimal remainingAmount, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Equals("AUD", StringComparison.OrdinalIgnoreCase))
            return (remainingAmount, currency ?? "AUD", 1m, "AUD");

        var rate = await GetRateToAudAsync(currency, cancellationToken);
        if (rate is null or <= 0)
            return (remainingAmount, currency, null, "MISSING FX RATE");

        return (Math.Round(remainingAmount * rate.Value, 2), currency, rate, "FX CONVERTED");
    }

    public async Task RefreshApFxAsync(string actor, CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var items = await db.ApOpenItems.ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            var (aud, currency, rate, status) = await ConvertToAudAsync(
                item.VendorName, item.RemainingAmount, cancellationToken);
            // Prefer explicit currency on the bill when set.
            if (!string.IsNullOrWhiteSpace(item.Currency) &&
                !item.Currency.Equals(currency, StringComparison.OrdinalIgnoreCase))
            {
                (aud, currency, rate, status) = await ConvertCurrencyToAudAsync(
                    item.Currency, item.RemainingAmount, cancellationToken);
            }
            item.Currency = currency;
            item.FxRateToAud = rate;
            item.OutstandingAud = aud;
            item.FxStatus = status;
        }
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ApFx.Refresh", nameof(ApOpenItem), null,
            new { Count = items.Count }, cancellationToken);
    }

    public async Task RefreshArFxAsync(string actor, CancellationToken cancellationToken = default)
    {
        await EnsureDefaultsAsync(cancellationToken);
        var items = await db.ArOpenItems.ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            var (aud, currency, rate, status) = await ConvertCurrencyToAudAsync(
                item.Currency, item.RemainingAmount, cancellationToken);
            item.Currency = currency;
            item.FxRateToAud = rate;
            item.OutstandingAud = aud;
            item.FxStatus = status;
        }
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ArFx.Refresh", nameof(ArOpenItem), null,
            new { Count = items.Count }, cancellationToken);
    }

    public async Task RefreshAllOpenItemFxAsync(string actor, CancellationToken cancellationToken = default)
    {
        await RefreshApFxAsync(actor, cancellationToken);
        await RefreshArFxAsync(actor, cancellationToken);
    }
}
