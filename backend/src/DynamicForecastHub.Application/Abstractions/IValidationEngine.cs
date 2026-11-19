namespace DynamicForecastHub.Application.Abstractions;

public interface IValidationEngine
{
    Task<ValidationRunSummary> RunAsync(string actor, CancellationToken cancellationToken = default);
}

public sealed record ValidationRunSummary(
    Guid RunId,
    int Passed,
    int Warning,
    int Rejected,
    DateTimeOffset ValidatedAt);
