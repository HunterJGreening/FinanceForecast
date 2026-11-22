using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Domain.Entities;

public class ValidationResult : IOwnedEntity
{
    public Guid OwnerUserId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RunId { get; set; }
    public DateTimeOffset ValidatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string EntityType { get; set; } = string.Empty; // ArOpenItem / ApOpenItem
    public Guid EntityId { get; set; }
    public ValidationStatus Status { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public Guid SourceId { get; set; }
}
