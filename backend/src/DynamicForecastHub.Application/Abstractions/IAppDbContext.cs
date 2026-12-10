using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<AppUser> Users { get; }
    DbSet<ImportBatch> ImportBatches { get; }
    DbSet<BcCustomer> BcCustomers { get; }
    DbSet<BcVendor> BcVendors { get; }
    DbSet<BcSalesInvoice> BcSalesInvoices { get; }
    DbSet<BcPurchaseInvoice> BcPurchaseInvoices { get; }
    DbSet<BcGlEntry> BcGlEntries { get; }
    DbSet<ArOpenItem> ArOpenItems { get; }
    DbSet<ApOpenItem> ApOpenItems { get; }
    DbSet<ValidationResult> ValidationResults { get; }
    DbSet<ForecastRun> ForecastRuns { get; }
    DbSet<ForecastLine> ForecastLines { get; }
    DbSet<ForecastAdjustment> ForecastAdjustments { get; }
    DbSet<AuditEvent> AuditEvents { get; }
    DbSet<AppSetting> AppSettings { get; }
    DbSet<HistoricalWeekStat> HistoricalWeekStats { get; }
    DbSet<ForecastSetup> ForecastSetups { get; }
    DbSet<RecurringAmount> RecurringAmounts { get; }
    DbSet<ArOverride> ArOverrides { get; }
    DbSet<ApOverride> ApOverrides { get; }
    DbSet<ManualAdjustment> ManualAdjustments { get; }
    DbSet<BankTransaction> BankTransactions { get; }
    DbSet<BankCategorisationRule> BankCategorisationRules { get; }
    DbSet<ForecastSnapshot> ForecastSnapshots { get; }
    DbSet<FinanceHistoryWeek> FinanceHistoryWeeks { get; }
    DbSet<FxRate> FxRates { get; }
    DbSet<SupplierCurrencyRule> SupplierCurrencyRules { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
