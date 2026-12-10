using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class OverrideService(IAppDbContext db, IAuditService audit, ISetupService setupService) : IOverrideService
{
    public async Task<IReadOnlyList<ArOverrideDto>> ListArAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.ArOverrides.AsNoTracking().OrderBy(o => o.InvoiceNumber).ToListAsync(cancellationToken);
        return rows.Select(o => new ArOverrideDto(
            o.InvoiceNumber, o.ExpectedReceiptDate, o.IncludeStatus, o.LineItemKey, o.Note)).ToList();
    }

    public async Task<ArOverrideDto> UpsertArAsync(
        UpsertArOverrideRequest request, string actor, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new InvalidOperationException("Invoice number is required.");

        var inv = request.InvoiceNumber.Trim();
        var row = await db.ArOverrides.FirstOrDefaultAsync(o => o.InvoiceNumber == inv, cancellationToken);
        if (row is null)
        {
            row = new ArOverride { InvoiceNumber = inv };
            db.ArOverrides.Add(row);
        }

        if (request.ExpectedReceiptDate is not null) row.ExpectedReceiptDate = request.ExpectedReceiptDate;
        if (request.IncludeStatus is not null)
        {
            if (request.IncludeStatus is not ("Include" or "Exclude"))
                throw new InvalidOperationException("IncludeStatus must be Include or Exclude.");
            row.IncludeStatus = request.IncludeStatus;
        }
        if (request.LineItemKey is not null)
        {
            var key = CashflowLineItemCatalog.MigrateLegacyKey(request.LineItemKey);
            var categories = await setupService.GetCategorySetAsync(cancellationToken);
            if (!categories.ReceiptKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("AR line item must be a receipt category.");
            row.LineItemKey = key;
        }
        if (request.Note is not null) row.Note = request.Note;

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ArOverride.Upsert", nameof(ArOverride), row.Id,
            new { row.InvoiceNumber, row.IncludeStatus, row.ExpectedReceiptDate, row.LineItemKey }, cancellationToken);
        return new ArOverrideDto(row.InvoiceNumber, row.ExpectedReceiptDate, row.IncludeStatus, row.LineItemKey, row.Note);
    }

    public async Task<IReadOnlyList<ApOverrideDto>> ListApAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.ApOverrides.AsNoTracking().OrderBy(o => o.InvoiceNumber).ToListAsync(cancellationToken);
        return rows.Select(o => new ApOverrideDto(o.InvoiceNumber, o.PayDate, o.PayStatus, o.LineItemKey, o.Note)).ToList();
    }

    public async Task<ApOverrideDto> UpsertApAsync(
        UpsertApOverrideRequest request, string actor, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
            throw new InvalidOperationException("Invoice number is required.");

        var inv = request.InvoiceNumber.Trim();
        var row = await db.ApOverrides.FirstOrDefaultAsync(o => o.InvoiceNumber == inv, cancellationToken);
        if (row is null)
        {
            row = new ApOverride { InvoiceNumber = inv };
            db.ApOverrides.Add(row);
        }

        if (request.PayDate is not null) row.PayDate = request.PayDate;
        if (request.PayStatus is not null)
        {
            if (request.PayStatus is not ("Pay" or "Hold"))
                throw new InvalidOperationException("PayStatus must be Pay or Hold.");
            row.PayStatus = request.PayStatus;
        }
        if (request.LineItemKey is not null)
        {
            var key = CashflowLineItemCatalog.MigrateLegacyKey(request.LineItemKey);
            var categories = await setupService.GetCategorySetAsync(cancellationToken);
            if (!categories.PaymentKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException("Line item must be a payment category.");
            row.LineItemKey = key;
        }
        if (request.Note is not null) row.Note = request.Note;

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ApOverride.Upsert", nameof(ApOverride), row.Id,
            new { row.InvoiceNumber, row.PayStatus, row.LineItemKey }, cancellationToken);
        return new ApOverrideDto(row.InvoiceNumber, row.PayDate, row.PayStatus, row.LineItemKey, row.Note);
    }

    public async Task<ArApSummaryDto> GetSummariesAsync(CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var arOverrides = (await db.ArOverrides.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
        var apOverrides = (await db.ApOverrides.AsNoTracking().ToListAsync(cancellationToken))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);

        var arItems = await db.ArOpenItems.AsNoTracking().ToListAsync(cancellationToken);
        var apItems = await db.ApOpenItems.AsNoTracking().ToListAsync(cancellationToken);

        var arByWeek = new decimal[13];
        decimal arBeyond = 0, arExcluded = 0;
        foreach (var item in arItems)
        {
            arOverrides.TryGetValue(item.InvoiceNumber, out var ov);
            if (ov?.IncludeStatus == "Exclude")
            {
                arExcluded += item.RemainingAmount;
                continue;
            }
            var cashDate = ov?.ExpectedReceiptDate ?? item.DueDate.AddDays(setup.ArLagDays);
            if (cashDate < setup.Week1Commencing) cashDate = setup.Week1Commencing;
            var week = setup.WeekForCashDate(cashDate);
            if (week is null) arBeyond += item.RemainingAmount;
            else arByWeek[week.Value - 1] += item.RemainingAmount;
        }

        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var apByLine = categories.PaymentKeys.ToDictionary(k => k, _ => new decimal[13], StringComparer.OrdinalIgnoreCase);
        // If every payment category is hidden, keep a bucket so orphaned AP amounts do not throw.
        if (apByLine.Count == 0)
            apByLine[CashflowLineItemCatalog.ApDefaultKey] = new decimal[13];
        decimal apBeyond = 0, apHold = 0;
        foreach (var item in apItems)
        {
            apOverrides.TryGetValue(item.InvoiceNumber, out var ov);
            if (ov?.PayStatus == "Hold")
            {
                apHold += item.OutstandingAud ?? item.RemainingAmount;
                continue;
            }
            var lineKey = categories.ResolveApLineKey(ov?.LineItemKey);
            if (!apByLine.ContainsKey(lineKey))
                lineKey = apByLine.Keys.First();
            var cashDate = ov?.PayDate ?? item.DueDate.AddDays(setup.ApLagDays);
            if (cashDate < setup.Week1Commencing) cashDate = setup.Week1Commencing;
            var week = setup.WeekForCashDate(cashDate);
            var aud = item.OutstandingAud ?? item.RemainingAmount;
            if (week is null) apBeyond += aud;
            else apByLine[lineKey][week.Value - 1] += aud;
        }

        var arOutstanding = arItems.Sum(i => i.RemainingAmount);
        var apOutstanding = apItems.Sum(i => i.OutstandingAud ?? i.RemainingAmount);
        var arInForecast = arByWeek.Sum();
        var apInForecast = apByLine.Values.Sum(a => a.Sum());

        return new ArApSummaryDto(
            arByWeek,
            arBeyond,
            arExcluded,
            arOutstanding,
            Math.Round(arOutstanding - arInForecast - arBeyond - arExcluded, 2),
            apByLine.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<decimal>)kv.Value),
            apBeyond,
            apHold,
            apOutstanding,
            Math.Round(apOutstanding - apInForecast - apBeyond - apHold, 2));
    }
}
