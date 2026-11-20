using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class ManualAdjustmentService(IAppDbContext db, IAuditService audit, ISetupService setupService) : IManualAdjustmentService
{
    public async Task<IReadOnlyList<ManualAdjustmentDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var labels = SetupService.ParseLabels(setup.LineItemLabelsJson);
        var rows = await db.ManualAdjustments.AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(500)
            .ToListAsync(cancellationToken);
        return rows.Select(a => ToDto(a, labels)).ToList();
    }

    public async Task<ManualAdjustmentDto> CreateAsync(
        CreateManualAdjustmentRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(request.LineItemKey);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        if (categories.Find(key) is not { BankOnly: false, Hidden: false } || key == "ignore")
            throw new InvalidOperationException($"Unknown line item '{request.LineItemKey}'.");
        if (request.WeekNumber is < 1 or > 13)
            throw new InvalidOperationException("Week must be between 1 and 13.");
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new InvalidOperationException("Reason is required.");

        var row = new ManualAdjustment
        {
            LoggedDate = request.LoggedDate ?? DateOnly.FromDateTime(DateTime.UtcNow.Date),
            WeekNumber = request.WeekNumber,
            LineItemKey = key,
            Amount = Math.Round(request.Amount, 2),
            Reason = request.Reason.Trim(),
            Status = "Active",
            LoggedBy = actor
        };
        db.ManualAdjustments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ManualAdjustment.Create", nameof(ManualAdjustment), row.Id,
            new { row.WeekNumber, row.LineItemKey, row.Amount }, cancellationToken);

        var setup = await setupService.GetEntityAsync(cancellationToken);
        return ToDto(row, SetupService.ParseLabels(setup.LineItemLabelsJson));
    }

    public async Task<ManualAdjustmentDto> SetStatusAsync(
        Guid id, string status, string actor, CancellationToken cancellationToken = default)
    {
        if (status is not ("Active" or "Reversed"))
            throw new InvalidOperationException("Status must be Active or Reversed.");

        var row = await db.ManualAdjustments.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Adjustment not found.");
        row.Status = status;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ManualAdjustment.Status", nameof(ManualAdjustment), row.Id,
            new { status }, cancellationToken);

        var setup = await setupService.GetEntityAsync(cancellationToken);
        return ToDto(row, SetupService.ParseLabels(setup.LineItemLabelsJson));
    }

    public async Task<decimal[]> SumActiveByLineAsync(string lineItemKey, CancellationToken cancellationToken = default)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(lineItemKey);
        var amounts = new decimal[13];
        var rows = await db.ManualAdjustments.AsNoTracking()
            .Where(a => a.Status == "Active" && a.LineItemKey == key)
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            if (row.WeekNumber is >= 1 and <= 13)
                amounts[row.WeekNumber - 1] += row.Amount;
        }
        return amounts;
    }

    public async Task<IReadOnlyList<NamedManualLineDto>> ListNamedLinesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.ManualAdjustments.AsNoTracking()
            .Where(a => a.Status == "Active")
            .ToListAsync(cancellationToken);

        var map = new Dictionary<(string Key, string Name), decimal[]>(StringTupleComparer.Instance);
        foreach (var row in rows)
        {
            var name = row.Reason.Trim();
            if (string.IsNullOrWhiteSpace(name)) continue;
            var key = (row.LineItemKey, name);
            if (!map.TryGetValue(key, out var amounts))
            {
                amounts = new decimal[13];
                map[key] = amounts;
            }
            if (row.WeekNumber is >= 1 and <= 13)
                amounts[row.WeekNumber - 1] += row.Amount;
        }

        return map
            .Select(kv => new NamedManualLineDto(kv.Key.Key, kv.Key.Name, kv.Value, kv.Value.Sum()))
            .OrderBy(x => x.LineItemKey, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<NamedManualLineDto> CreateNamedLineAsync(
        CreateNamedManualLineRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var key = await NormalizeLineKeyAsync(request.LineItemKey, cancellationToken);
        var name = NormalizeName(request.Name);

        var existing = await db.ManualAdjustments.AsNoTracking()
            .AnyAsync(a => a.Status == "Active" && a.LineItemKey == key && a.Reason == name, cancellationToken);
        if (existing)
            throw new InvalidOperationException($"A manual row named '{name}' already exists under this category.");

        var week = request.WeekNumber ?? 1;
        if (week is < 1 or > 13)
            throw new InvalidOperationException("Week must be between 1 and 13.");
        var amount = Math.Round(request.Amount ?? 0m, 2);

        db.ManualAdjustments.Add(new ManualAdjustment
        {
            LoggedDate = DateOnly.FromDateTime(DateTime.UtcNow.Date),
            WeekNumber = week,
            LineItemKey = key,
            Amount = amount,
            Reason = name,
            Status = "Active",
            LoggedBy = actor
        });
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ManualAdjustment.NamedCreate", nameof(ManualAdjustment), null,
            new { key, name, week, amount }, cancellationToken);

        return await GetNamedLineAsync(key, name, cancellationToken);
    }

    public async Task<NamedManualLineDto> UpsertNamedCellAsync(
        UpsertNamedManualCellRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var key = await NormalizeLineKeyAsync(request.LineItemKey, cancellationToken);
        var name = NormalizeName(request.Name);
        if (request.WeekNumber is < 1 or > 13)
            throw new InvalidOperationException("Week must be between 1 and 13.");
        var amount = Math.Round(request.Amount, 2);

        var active = await db.ManualAdjustments
            .Where(a => a.Status == "Active" && a.LineItemKey == key && a.Reason == name && a.WeekNumber == request.WeekNumber)
            .ToListAsync(cancellationToken);

        if (amount == 0)
        {
            foreach (var row in active)
                row.Status = "Reversed";
            // Keep the named row visible even when all weeks are zero.
            if (!await db.ManualAdjustments.AnyAsync(
                    a => a.Status == "Active" && a.LineItemKey == key && a.Reason == name && a.WeekNumber != request.WeekNumber,
                    cancellationToken)
                && !active.Any(a => a.Amount == 0 && a.WeekNumber == 1))
            {
                db.ManualAdjustments.Add(new ManualAdjustment
                {
                    LoggedDate = DateOnly.FromDateTime(DateTime.UtcNow.Date),
                    WeekNumber = 1,
                    LineItemKey = key,
                    Amount = 0,
                    Reason = name,
                    Status = "Active",
                    LoggedBy = actor
                });
            }
        }
        else if (active.Count == 0)
        {
            db.ManualAdjustments.Add(new ManualAdjustment
            {
                LoggedDate = DateOnly.FromDateTime(DateTime.UtcNow.Date),
                WeekNumber = request.WeekNumber,
                LineItemKey = key,
                Amount = amount,
                Reason = name,
                Status = "Active",
                LoggedBy = actor
            });
        }
        else
        {
            active[0].Amount = amount;
            for (var i = 1; i < active.Count; i++)
                active[i].Status = "Reversed";
            // Drop placeholder zero rows on other weeks for this name when real amounts exist.
            var zeros = await db.ManualAdjustments
                .Where(a => a.Status == "Active" && a.LineItemKey == key && a.Reason == name
                            && a.Amount == 0 && a.WeekNumber != request.WeekNumber)
                .ToListAsync(cancellationToken);
            foreach (var z in zeros)
                z.Status = "Reversed";
        }

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ManualAdjustment.NamedUpsert", nameof(ManualAdjustment), null,
            new { key, name, request.WeekNumber, amount }, cancellationToken);

        return await GetNamedLineAsync(key, name, cancellationToken);
    }

    public async Task RemoveNamedLineAsync(
        string lineItemKey, string name, string actor, CancellationToken cancellationToken = default)
    {
        var key = await NormalizeLineKeyAsync(lineItemKey, cancellationToken);
        var n = NormalizeName(name);
        var rows = await db.ManualAdjustments
            .Where(a => a.Status == "Active" && a.LineItemKey == key && a.Reason == n)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            throw new InvalidOperationException("Named manual row not found.");
        foreach (var row in rows)
            row.Status = "Reversed";
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "ManualAdjustment.NamedRemove", nameof(ManualAdjustment), null,
            new { key, name = n }, cancellationToken);
    }

    private async Task<NamedManualLineDto> GetNamedLineAsync(
        string key, string name, CancellationToken cancellationToken)
    {
        var amounts = new decimal[13];
        var rows = await db.ManualAdjustments.AsNoTracking()
            .Where(a => a.Status == "Active" && a.LineItemKey == key && a.Reason == name)
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            if (row.WeekNumber is >= 1 and <= 13)
                amounts[row.WeekNumber - 1] += row.Amount;
        }
        return new NamedManualLineDto(key, name, amounts, amounts.Sum());
    }

    private async Task<string> NormalizeLineKeyAsync(string lineItemKey, CancellationToken cancellationToken)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(lineItemKey);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        if (categories.Find(key) is not { BankOnly: false, Hidden: false } || key == "ignore")
            throw new InvalidOperationException($"Unknown line item '{lineItemKey}'.");
        return key;
    }

    private static string NormalizeName(string name)
    {
        var n = name.Trim();
        if (string.IsNullOrWhiteSpace(n))
            throw new InvalidOperationException("Name is required.");
        if (n.Length > 120)
            throw new InvalidOperationException("Name must be 120 characters or fewer.");
        return n;
    }

    private static ManualAdjustmentDto ToDto(ManualAdjustment a, Dictionary<string, string> labels) =>
        new(
            a.Id,
            a.LoggedDate,
            a.WeekNumber,
            a.LineItemKey,
            CashflowLineItemCatalog.Label(a.LineItemKey, labels),
            a.Amount,
            a.Reason,
            a.Status,
            a.LoggedBy,
            a.CreatedAt,
            a.WeekNumber is >= 1 and <= 13 ? "OK" : "Not in window");

    private sealed class StringTupleComparer : IEqualityComparer<(string Key, string Name)>
    {
        public static readonly StringTupleComparer Instance = new();
        public bool Equals((string Key, string Name) x, (string Key, string Name) y) =>
            string.Equals(x.Key, y.Key, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
        public int GetHashCode((string Key, string Name) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Name));
    }
}
