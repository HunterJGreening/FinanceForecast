namespace DynamicForecastHub.Application.Abstractions;

public interface ISnapshotService
{
    Task<SnapshotsSheetDto> GetAsync(CancellationToken cancellationToken = default);
    Task<SnapshotsSheetDto> LockWeekAsync(int weekNumber, string actor, CancellationToken cancellationToken = default);
    Task UnlockWeekAsync(int weekNumber, string actor, CancellationToken cancellationToken = default);
}

public sealed record SnapshotsSheetDto(
    IReadOnlyList<DateOnly> WeekCommencingDates,
    IReadOnlyList<string> Statuses,
    IReadOnlyList<SnapshotWeekDto> Weeks);

public sealed record SnapshotWeekDto(
    int WeekNumber,
    bool Locked,
    IReadOnlyDictionary<string, decimal>? Amounts);
