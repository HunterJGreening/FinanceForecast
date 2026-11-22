namespace DynamicForecastHub.Domain.Entities;

public class BankTransaction : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; }
    public string Description { get; set; } = string.Empty;
    /// <summary>Money in +, money out −, in AUD (after FX).</summary>
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    /// <summary>Optional category override (line-item key or label).</summary>
    public string? CategoryOverride { get; set; }

    /// <summary>Bank Extract account number / name.</summary>
    public string? Account { get; set; }
    /// <summary>Original extract currency (AUD/USD/EUR/JPY…).</summary>
    public string? Currency { get; set; }
    /// <summary>Signed original amount before FX (CR +, DR −).</summary>
    public decimal? OriginalAmount { get; set; }
    /// <summary>FX rate used (or override) to convert OriginalAmount → Amount.</summary>
    public decimal? FxRateToAud { get; set; }
    /// <summary>Optional per-line FX override from Bank Extract col X.</summary>
    public decimal? FxRateOverride { get; set; }
    /// <summary>Dr / Cr indicator from extract.</summary>
    public string? TransactionIndicator { get; set; }
    /// <summary>Source row index in last Bank Extract import (optional).</summary>
    public int? ExtractRow { get; set; }
    /// <summary>Cached QA flags (No AUD / Before week 1 / After week 13 / Possible duplicate).</summary>
    public string? Flags { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
