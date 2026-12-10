using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Infrastructure.Auth;
using DynamicForecastHub.Infrastructure.Bc;
using DynamicForecastHub.Infrastructure.Email;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DynamicForecastHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var envName = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environments.Production;
        var isDev = string.Equals(envName, Environments.Development, StringComparison.OrdinalIgnoreCase);

        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            if (!isDev)
                throw new InvalidOperationException("ConnectionStrings:Default must be set outside Development.");
            connectionString =
                "Host=localhost;Port=5433;Database=dynamic_forecast_hub;Username=dfh;Password=dfh_dev_password";
        }

        services.AddDataProtection();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
        services.AddScoped<IAuthService, AuthService>();

        if (!string.IsNullOrWhiteSpace(configuration["Smtp:Host"]))
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, ConsoleEmailSender>();

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IOpenItemImportWriter, OpenItemImportWriter>();
        services.AddScoped<IMockBcImportService, MockBcImportService>();
        services.AddScoped<IExcelImportService, ExcelImportService>();
        services.AddScoped<IPaymentHistoryCsvImportService, PaymentHistoryCsvImportService>();
        services.AddScoped<IDataSourceConnectionService, DataSourceConnectionService>();

        return services;
    }
}
