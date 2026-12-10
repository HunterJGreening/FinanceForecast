namespace DynamicForecastHub.Application.Abstractions;

public interface IWeekWindowRollService
{
    /// <summary>
    /// Advance Week1 to the current Monday (Australia/Sydney), archiving finished weeks.
    /// Idempotent. Returns how many single-week rolls were applied.
    /// </summary>
    Task<int> EnsureWindowCurrentAsync(
        string actor = "system.roll",
        bool rebuildForecast = true,
        CancellationToken cancellationToken = default);
}
