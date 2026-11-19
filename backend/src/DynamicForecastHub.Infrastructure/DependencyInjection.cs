using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Infrastructure.Auth;
using DynamicForecastHub.Infrastructure.Bc;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicForecastHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? "Host=localhost;Port=5433;Database=dynamic_forecast_hub;Username=dfh;Password=dfh_dev_password";

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IOpenItemImportWriter, OpenItemImportWriter>();
        services.AddScoped<IMockBcImportService, MockBcImportService>();
        services.AddScoped<IExcelImportService, ExcelImportService>();
        services.AddScoped<IPaymentHistoryCsvImportService, PaymentHistoryCsvImportService>();
        services.AddScoped<IDataSourceConnectionService, DataSourceConnectionService>();
        services.AddScoped<BusinessCentralSettingsStore>();
        services.AddScoped<IBusinessCentralSettingsStore>(sp => sp.GetRequiredService<BusinessCentralSettingsStore>());
        services.AddScoped<IBusinessCentralImportService, BusinessCentralImportService>();
        services.AddHttpClient("BusinessCentral");
        services.AddSingleton<IEntraTokenValidator, StubEntraTokenValidator>();

        return services;
    }
}
