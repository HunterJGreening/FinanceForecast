using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicForecastHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IForecastEngine, ForecastEngine>();
        services.AddScoped<IForecastQueryService, ForecastQueryService>();
        services.AddScoped<ISetupService, SetupService>();
        services.AddScoped<IRecurringService, RecurringService>();
        services.AddScoped<IManualAdjustmentService, ManualAdjustmentService>();
        services.AddScoped<IOverrideService, OverrideService>();
        services.AddScoped<IOpenItemReviewService, OpenItemReviewService>();
        services.AddScoped<IBankService, BankService>();
        services.AddScoped<IFxService, FxService>();
        services.AddScoped<IColumnConfigService, ColumnConfigService>();
        services.AddScoped<IActualsService, ActualsService>();
        services.AddScoped<ISnapshotService, SnapshotService>();
        services.AddScoped<IVarianceService, VarianceService>();
        services.AddScoped<ILineageService, LineageService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IFinanceHistoryService, FinanceHistoryService>();
        services.AddScoped<IImportHistoryService, ImportHistoryService>();
        services.AddScoped<IWeekWindowRollService, WeekWindowRollService>();
        return services;
    }
}
