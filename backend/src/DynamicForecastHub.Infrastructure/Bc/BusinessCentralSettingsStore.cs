using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DynamicForecastHub.Infrastructure.Bc;

public sealed class BusinessCentralSettingsStore(AppDbContext db, IConfiguration config) : IBusinessCentralSettingsStore
{
    private const string Prefix = "Bc:";

    public async Task<BusinessCentralSettingsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var map = await db.AppSettings.AsNoTracking()
            .Where(s => s.Key.StartsWith(Prefix))
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var secretFromEnv = !string.IsNullOrWhiteSpace(config["BusinessCentral:ClientSecret"]);
        var secretFromDb = map.TryGetValue($"{Prefix}ClientSecret", out var s) && !string.IsNullOrWhiteSpace(s);

        return new BusinessCentralSettingsDto(
            map.GetValueOrDefault($"{Prefix}TenantId", config["BusinessCentral:TenantId"] ?? ""),
            map.GetValueOrDefault($"{Prefix}Environment", config["BusinessCentral:Environment"] ?? "production"),
            map.GetValueOrDefault($"{Prefix}CompanyId", config["BusinessCentral:CompanyId"] ?? ""),
            map.GetValueOrDefault($"{Prefix}ClientId", config["BusinessCentral:ClientId"] ?? ""),
            secretFromEnv || secretFromDb);
    }

    public async Task SaveAsync(BusinessCentralSettingsUpdate update, CancellationToken cancellationToken = default)
    {
        await Upsert($"{Prefix}TenantId", update.TenantId, cancellationToken);
        await Upsert($"{Prefix}Environment", update.Environment, cancellationToken);
        await Upsert($"{Prefix}CompanyId", update.CompanyId, cancellationToken);
        await Upsert($"{Prefix}ClientId", update.ClientId, cancellationToken);
        if (!string.IsNullOrWhiteSpace(update.ClientSecret))
            await Upsert($"{Prefix}ClientSecret", update.ClientSecret, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.AppSettings
            .Where(s => s.Key.StartsWith(Prefix))
            .ToListAsync(cancellationToken);
        db.AppSettings.RemoveRange(rows);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(BusinessCentralSettingsDto Settings, string? ClientSecret)> GetWithSecretAsync(
        CancellationToken cancellationToken = default)
    {
        var dto = await GetAsync(cancellationToken);
        var envSecret = config["BusinessCentral:ClientSecret"];
        if (!string.IsNullOrWhiteSpace(envSecret))
            return (dto, envSecret);

        var dbSecret = await db.AppSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == $"{Prefix}ClientSecret", cancellationToken);
        return (dto, dbSecret?.Value);
    }

    private async Task Upsert(string key, string value, CancellationToken ct)
    {
        var existing = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
            db.AppSettings.Add(new AppSetting { Key = key, Value = value ?? "" });
        else
            existing.Value = value ?? "";
    }
}
