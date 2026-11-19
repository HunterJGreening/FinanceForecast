namespace DynamicForecastHub.Domain.Entities;

public class BankCategorisationRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Keyword { get; set; } = string.Empty;
    public string LineItemKey { get; set; } = string.Empty;
    public string? Note { get; set; }
    /// <summary>Lower sort order = higher priority (first match wins).</summary>
    public int SortOrder { get; set; }
}
