namespace DynamicForecastHub.Domain.Entities;

public interface IOwnedEntity
{
    Guid OwnerUserId { get; set; }
}
