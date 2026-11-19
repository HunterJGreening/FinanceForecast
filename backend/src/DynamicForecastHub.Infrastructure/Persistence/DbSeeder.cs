using DynamicForecastHub.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DynamicForecastHub.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        logger.LogInformation("Applying EF migrations...");
        await db.Database.MigrateAsync(cancellationToken);

        // Start empty — AR/AP come from Data Sources imports only (no demo seed).
        logger.LogInformation("Migrations applied; waiting for user imports (no demo dataset).");
    }
}
