using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext, IAppDbContext
{
    private readonly Guid _ownerUserId;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser currentUser)
        : base(options)
    {
        _ownerUserId = currentUser.UserId ?? Guid.Empty;
    }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<BcCustomer> BcCustomers => Set<BcCustomer>();
    public DbSet<BcVendor> BcVendors => Set<BcVendor>();
    public DbSet<BcSalesInvoice> BcSalesInvoices => Set<BcSalesInvoice>();
    public DbSet<BcPurchaseInvoice> BcPurchaseInvoices => Set<BcPurchaseInvoice>();
    public DbSet<BcGlEntry> BcGlEntries => Set<BcGlEntry>();
    public DbSet<ArOpenItem> ArOpenItems => Set<ArOpenItem>();
    public DbSet<ApOpenItem> ApOpenItems => Set<ApOpenItem>();
    public DbSet<ValidationResult> ValidationResults => Set<ValidationResult>();
    public DbSet<ForecastRun> ForecastRuns => Set<ForecastRun>();
    public DbSet<ForecastLine> ForecastLines => Set<ForecastLine>();
    public DbSet<ForecastAdjustment> ForecastAdjustments => Set<ForecastAdjustment>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<HistoricalWeekStat> HistoricalWeekStats => Set<HistoricalWeekStat>();
    public DbSet<ForecastSetup> ForecastSetups => Set<ForecastSetup>();
    public DbSet<RecurringAmount> RecurringAmounts => Set<RecurringAmount>();
    public DbSet<ArOverride> ArOverrides => Set<ArOverride>();
    public DbSet<ApOverride> ApOverrides => Set<ApOverride>();
    public DbSet<ManualAdjustment> ManualAdjustments => Set<ManualAdjustment>();
    public DbSet<BankTransaction> BankTransactions => Set<BankTransaction>();
    public DbSet<BankCategorisationRule> BankCategorisationRules => Set<BankCategorisationRule>();
    public DbSet<ForecastSnapshot> ForecastSnapshots => Set<ForecastSnapshot>();
    public DbSet<FinanceHistoryWeek> FinanceHistoryWeeks => Set<FinanceHistoryWeek>();
    public DbSet<FxRate> FxRates => Set<FxRate>();
    public DbSet<SupplierCurrencyRule> SupplierCurrencyRules => Set<SupplierCurrencyRule>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (_ownerUserId != Guid.Empty)
        {
            foreach (var entry in ChangeTracker.Entries<IOwnedEntity>())
            {
                if (entry.State == EntityState.Added && entry.Entity.OwnerUserId == Guid.Empty)
                    entry.Entity.OwnerUserId = _ownerUserId;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
            e.HasIndex(x => x.NormalizedPhone).IsUnique();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.NormalizedEmail).HasMaxLength(256);
            e.Property(x => x.PhoneNumber).HasMaxLength(32);
            e.Property(x => x.NormalizedPhone).HasMaxLength(32);
            e.Property(x => x.DisplayName).HasMaxLength(256);
            e.Property(x => x.PasswordHash).HasMaxLength(512);
            e.Property(x => x.SubscriptionPlan).HasMaxLength(32);
            e.Property(x => x.CardBrand).HasMaxLength(32);
            e.Property(x => x.CardLast4).HasMaxLength(4);
            e.Property(x => x.BillingName).HasMaxLength(256);
            e.Property(x => x.PasswordResetTokenHash).HasMaxLength(128);
            e.Property(x => x.EmailConfirmTokenHash).HasMaxLength(128);
            e.Property(x => x.MfaSecretProtected).HasMaxLength(512);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.OwnerUserId);
            e.Property(x => x.TokenHash).HasMaxLength(128);
        });

        modelBuilder.Entity<ImportBatch>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasMaxLength(64);
            e.Property(x => x.Source).HasMaxLength(128);
            e.Property(x => x.FileName).HasMaxLength(512);
            e.HasIndex(x => x.OwnerUserId);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<BcCustomer>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.ExternalId })
                .IsUnique()
                .HasFilter("\"IsLive\" = TRUE");
            e.Property(x => x.ExternalId).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(256);
            e.Property(x => x.CreditLimit).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<BcVendor>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.ExternalId })
                .IsUnique()
                .HasFilter("\"IsLive\" = TRUE");
            e.Property(x => x.ExternalId).HasMaxLength(64);
            e.Property(x => x.Name).HasMaxLength(256);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<BcSalesInvoice>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.ExternalId })
                .IsUnique()
                .HasFilter("\"IsLive\" = TRUE");
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.RemainingAmount).HasPrecision(18, 2);
            e.Property(x => x.InvoiceNumber).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<BcPurchaseInvoice>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.ExternalId })
                .IsUnique()
                .HasFilter("\"IsLive\" = TRUE");
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.RemainingAmount).HasPrecision(18, 2);
            e.Property(x => x.InvoiceNumber).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<BcGlEntry>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.ExternalId })
                .IsUnique()
                .HasFilter("\"IsLive\" = TRUE");
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.AccountCode).HasMaxLength(32);
            e.Property(x => x.Category).HasMaxLength(32);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<ArOpenItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.BcSalesInvoiceId);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.RemainingAmount).HasPrecision(18, 2);
            e.Property(x => x.OutstandingAud).HasPrecision(18, 2);
            e.Property(x => x.FxRateToAud).HasPrecision(18, 6);
            e.Property(x => x.Currency).HasMaxLength(16);
            e.Property(x => x.FxStatus).HasMaxLength(32);
            e.Property(x => x.Country).HasMaxLength(16);
            e.Property(x => x.LineItemKey).HasMaxLength(64);
            e.Property(x => x.ReviewStatus).HasConversion<string>().HasMaxLength(32);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<ApOpenItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.BcPurchaseInvoiceId);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.RemainingAmount).HasPrecision(18, 2);
            e.Property(x => x.OutstandingAud).HasPrecision(18, 2);
            e.Property(x => x.FxRateToAud).HasPrecision(18, 6);
            e.Property(x => x.Currency).HasMaxLength(16);
            e.Property(x => x.FxStatus).HasMaxLength(32);
            e.Property(x => x.Country).HasMaxLength(16);
            e.Property(x => x.ReviewStatus).HasConversion<string>().HasMaxLength(32);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<ValidationResult>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.RunId);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.RuleCode).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<ForecastRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.OpeningCash).HasPrecision(18, 2);
            e.HasMany(x => x.Lines).WithOne(x => x.ForecastRun!).HasForeignKey(x => x.ForecastRunId);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId && x.IsLive);
        });

        modelBuilder.Entity<ForecastLine>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ForecastRunId, x.Scenario, x.WeekNumber, x.Flow });
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Scenario).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Flow).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.PartyName).HasMaxLength(256);
            e.Property(x => x.InvoiceNumber).HasMaxLength(64);
            e.Property(x => x.SourceType).HasMaxLength(128);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<ForecastAdjustment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ForecastLineId);
            e.Property(x => x.OriginalAmount).HasPrecision(18, 2);
            e.Property(x => x.NewAmount).HasPrecision(18, 2);
            e.Property(x => x.Scenario).HasConversion<string>().HasMaxLength(32);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<AuditEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Timestamp);
            e.Property(x => x.Action).HasMaxLength(128);
            e.Property(x => x.EntityType).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<AppSetting>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.Key }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(128);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<HistoricalWeekStat>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Flow, x.WeekNumber, x.PartyExternalId });
            e.Property(x => x.AverageAmount).HasPrecision(18, 2);
            e.Property(x => x.Flow).HasMaxLength(16);
            e.Property(x => x.PartyName).HasMaxLength(256);
            e.Property(x => x.PartyExternalId).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<ForecastSetup>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.OwnerUserId).IsUnique();
            e.Property(x => x.BusinessName).HasMaxLength(256);
            e.Property(x => x.Currency).HasMaxLength(16);
            e.Property(x => x.OpeningCash).HasPrecision(18, 2);
            e.Property(x => x.MinimumCashBuffer).HasPrecision(18, 2);
            e.Property(x => x.StatementClosingBalance).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<RecurringAmount>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.LineItemKey, x.WeekNumber }).IsUnique();
            e.Property(x => x.LineItemKey).HasMaxLength(64);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<ArOverride>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.InvoiceNumber }).IsUnique();
            e.Property(x => x.InvoiceNumber).HasMaxLength(64);
            e.Property(x => x.IncludeStatus).HasMaxLength(16);
            e.Property(x => x.LineItemKey).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<ApOverride>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.InvoiceNumber }).IsUnique();
            e.Property(x => x.InvoiceNumber).HasMaxLength(64);
            e.Property(x => x.PayStatus).HasMaxLength(16);
            e.Property(x => x.LineItemKey).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<ManualAdjustment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Status, x.WeekNumber, x.LineItemKey });
            e.Property(x => x.LineItemKey).HasMaxLength(64);
            e.Property(x => x.Status).HasMaxLength(16);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.LoggedBy).HasMaxLength(128);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<BankTransaction>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Date);
            e.Property(x => x.Description).HasMaxLength(512);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Reference).HasMaxLength(128);
            e.Property(x => x.CategoryOverride).HasMaxLength(64);
            e.Property(x => x.Account).HasMaxLength(128);
            e.Property(x => x.Currency).HasMaxLength(16);
            e.Property(x => x.OriginalAmount).HasPrecision(18, 2);
            e.Property(x => x.FxRateToAud).HasPrecision(18, 6);
            e.Property(x => x.FxRateOverride).HasPrecision(18, 6);
            e.Property(x => x.TransactionIndicator).HasMaxLength(8);
            e.Property(x => x.Flags).HasMaxLength(256);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<FxRate>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.Currency }).IsUnique();
            e.Property(x => x.Currency).HasMaxLength(16);
            e.Property(x => x.RateToAud).HasPrecision(18, 6);
            e.Property(x => x.SourceNote).HasMaxLength(256);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<SupplierCurrencyRule>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.SupplierName }).IsUnique();
            e.Property(x => x.SupplierName).HasMaxLength(256);
            e.Property(x => x.Currency).HasMaxLength(16);
            e.Property(x => x.Note).HasMaxLength(256);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<BankCategorisationRule>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.SortOrder);
            e.Property(x => x.Keyword).HasMaxLength(128);
            e.Property(x => x.LineItemKey).HasMaxLength(64);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<ForecastSnapshot>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.WeekNumber }).IsUnique();
            e.Property(x => x.LockedBy).HasMaxLength(128);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });

        modelBuilder.Entity<FinanceHistoryWeek>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerUserId, x.WeekCommencing }).IsUnique();
            e.Property(x => x.OpeningCash).HasPrecision(18, 2);
            e.Property(x => x.ClosingCash).HasPrecision(18, 2);
            e.Property(x => x.NetCash).HasPrecision(18, 2);
            e.Property(x => x.Source).HasMaxLength(32);
            e.Property(x => x.ClosedBy).HasMaxLength(128);
            e.HasQueryFilter(x => x.OwnerUserId == _ownerUserId);
        });
    }
}
