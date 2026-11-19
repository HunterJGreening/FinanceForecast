using DynamicForecastHub.Domain.Entities;

namespace DynamicForecastHub.Application.Abstractions;

public interface IMockBcImportService
{
    Task<ImportBatch> RunImportAsync(string actor, CancellationToken cancellationToken = default);
}
