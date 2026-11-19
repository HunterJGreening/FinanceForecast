using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Services;

public sealed class ValidationEngine(IAppDbContext db, IAuditService audit) : IValidationEngine
{
    public async Task<ValidationRunSummary> RunAsync(string actor, CancellationToken cancellationToken = default)
    {
        var runId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var results = new List<ValidationResult>();

        var arItems = await db.ArOpenItems.AsNoTracking().ToListAsync(cancellationToken);
        var apItems = await db.ApOpenItems.AsNoTracking().ToListAsync(cancellationToken);

        var arDupes = arItems.GroupBy(x => x.InvoiceNumber).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var apDupes = apItems.GroupBy(x => x.InvoiceNumber).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();

        foreach (var item in arItems)
            results.AddRange(ValidateAr(item, runId, now, arDupes));

        foreach (var item in apItems)
            results.AddRange(ValidateAp(item, runId, now, apDupes));

        // Keep only latest run results for simplicity of demo queries
        var existing = await db.ValidationResults.ToListAsync(cancellationToken);
        db.ValidationResults.RemoveRange(existing);
        await db.ValidationResults.AddRangeAsync(results, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var summary = new ValidationRunSummary(
            runId,
            results.Count(r => r.Status == ValidationStatus.Passed),
            results.Count(r => r.Status == ValidationStatus.Warning),
            results.Count(r => r.Status == ValidationStatus.Rejected),
            now);

        await audit.WriteAsync(actor, "Validation.Run", "ValidationRun", runId, summary, cancellationToken);
        return summary;
    }

    private static IEnumerable<ValidationResult> ValidateAr(ArOpenItem item, Guid runId, DateTimeOffset now, HashSet<string> dupes)
    {
        var issues = new List<(ValidationStatus Status, string Code, string Message)>();

        if (string.IsNullOrWhiteSpace(item.CustomerExternalId) || string.IsNullOrWhiteSpace(item.CustomerName))
            issues.Add((ValidationStatus.Rejected, "MISSING_PARTY", "Customer is missing on AR open item."));

        if (item.RemainingAmount < 0)
            issues.Add((ValidationStatus.Rejected, "NEGATIVE_BALANCE", "Remaining amount is negative."));

        if (item.DueDate < item.InvoiceDate)
            issues.Add((ValidationStatus.Rejected, "INVALID_DATES", "Due date is before invoice date."));

        if (dupes.Contains(item.InvoiceNumber))
            issues.Add((ValidationStatus.Rejected, "DUPLICATE", $"Duplicate AR invoice number {item.InvoiceNumber}."));

        if (item.DaysOutstanding > 90)
            issues.Add((ValidationStatus.Warning, "AGING_HIGH", "Invoice outstanding over 90 days."));

        if (issues.Count == 0)
        {
            yield return Make(item.Id, nameof(ArOpenItem), item.SourceType, item.SourceId, runId, now,
                ValidationStatus.Passed, "OK", "AR item passed validation.");
            yield break;
        }

        foreach (var issue in issues)
            yield return Make(item.Id, nameof(ArOpenItem), item.SourceType, item.SourceId, runId, now,
                issue.Status, issue.Code, issue.Message);
    }

    private static IEnumerable<ValidationResult> ValidateAp(ApOpenItem item, Guid runId, DateTimeOffset now, HashSet<string> dupes)
    {
        var issues = new List<(ValidationStatus Status, string Code, string Message)>();

        if (string.IsNullOrWhiteSpace(item.VendorExternalId) || string.IsNullOrWhiteSpace(item.VendorName))
            issues.Add((ValidationStatus.Rejected, "MISSING_PARTY", "Vendor is missing on AP open item."));

        if (item.RemainingAmount < 0)
            issues.Add((ValidationStatus.Rejected, "NEGATIVE_BALANCE", "Remaining amount is negative."));

        if (item.DueDate < item.InvoiceDate)
            issues.Add((ValidationStatus.Rejected, "INVALID_DATES", "Due date is before invoice date."));

        if (dupes.Contains(item.InvoiceNumber))
            issues.Add((ValidationStatus.Rejected, "DUPLICATE", $"Duplicate AP invoice number {item.InvoiceNumber}."));

        if (item.DaysUntilDue <= 7 && item.RemainingAmount > 50_000m)
            issues.Add((ValidationStatus.Warning, "CASH_PRESSURE", "Large AP obligation due within 7 days."));

        if (issues.Count == 0)
        {
            yield return Make(item.Id, nameof(ApOpenItem), item.SourceType, item.SourceId, runId, now,
                ValidationStatus.Passed, "OK", "AP item passed validation.");
            yield break;
        }

        foreach (var issue in issues)
            yield return Make(item.Id, nameof(ApOpenItem), item.SourceType, item.SourceId, runId, now,
                issue.Status, issue.Code, issue.Message);
    }

    private static ValidationResult Make(
        Guid entityId, string entityType, string sourceType, Guid sourceId,
        Guid runId, DateTimeOffset now, ValidationStatus status, string code, string message) =>
        new()
        {
            RunId = runId,
            ValidatedAt = now,
            EntityType = entityType,
            EntityId = entityId,
            Status = status,
            RuleCode = code,
            Message = message,
            SourceType = sourceType,
            SourceId = sourceId
        };
}
