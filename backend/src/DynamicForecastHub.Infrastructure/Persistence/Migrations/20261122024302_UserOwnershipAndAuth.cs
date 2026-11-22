using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DynamicForecastHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserOwnershipAndAuth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SupplierCurrencyRules_SupplierName",
                table: "SupplierCurrencyRules");

            migrationBuilder.DropIndex(
                name: "IX_RecurringAmounts_LineItemKey_WeekNumber",
                table: "RecurringAmounts");

            migrationBuilder.DropIndex(
                name: "IX_FxRates_Currency",
                table: "FxRates");

            migrationBuilder.DropIndex(
                name: "IX_ForecastSnapshots_WeekNumber",
                table: "ForecastSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_BcVendors_ExternalId",
                table: "BcVendors");

            migrationBuilder.DropIndex(
                name: "IX_BcSalesInvoices_ExternalId",
                table: "BcSalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_BcPurchaseInvoices_ExternalId",
                table: "BcPurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_BcGlEntries_ExternalId",
                table: "BcGlEntries");

            migrationBuilder.DropIndex(
                name: "IX_BcCustomers_ExternalId",
                table: "BcCustomers");

            migrationBuilder.DropIndex(
                name: "IX_ArOverrides_InvoiceNumber",
                table: "ArOverrides");

            migrationBuilder.DropIndex(
                name: "IX_AppSettings_Key",
                table: "AppSettings");

            migrationBuilder.DropIndex(
                name: "IX_ApOverrides_InvoiceNumber",
                table: "ApOverrides");

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ValidationResults",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "SupplierCurrencyRules",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "RecurringAmounts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ManualAdjustments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ImportBatches",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "HistoricalWeekStats",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "FxRates",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ForecastSnapshots",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ForecastSetups",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ForecastRuns",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ForecastLines",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ForecastAdjustments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "BcVendors",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "BcSalesInvoices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "BcPurchaseInvoices",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "BcGlEntries",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "BcCustomers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "BankTransactions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "BankCategorisationRules",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "AuditEvents",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ArOverrides",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ArOpenItems",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "AppSettings",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ApOverrides",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                table: "ApOpenItems",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierCurrencyRules_OwnerUserId_SupplierName",
                table: "SupplierCurrencyRules",
                columns: new[] { "OwnerUserId", "SupplierName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringAmounts_OwnerUserId_LineItemKey_WeekNumber",
                table: "RecurringAmounts",
                columns: new[] { "OwnerUserId", "LineItemKey", "WeekNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_OwnerUserId",
                table: "ImportBatches",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_FxRates_OwnerUserId_Currency",
                table: "FxRates",
                columns: new[] { "OwnerUserId", "Currency" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastSnapshots_OwnerUserId_WeekNumber",
                table: "ForecastSnapshots",
                columns: new[] { "OwnerUserId", "WeekNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastSetups_OwnerUserId",
                table: "ForecastSetups",
                column: "OwnerUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcVendors_OwnerUserId_ExternalId",
                table: "BcVendors",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcSalesInvoices_OwnerUserId_ExternalId",
                table: "BcSalesInvoices",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcPurchaseInvoices_OwnerUserId_ExternalId",
                table: "BcPurchaseInvoices",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcGlEntries_OwnerUserId_ExternalId",
                table: "BcGlEntries",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcCustomers_OwnerUserId_ExternalId",
                table: "BcCustomers",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArOverrides_OwnerUserId_InvoiceNumber",
                table: "ArOverrides",
                columns: new[] { "OwnerUserId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSettings_OwnerUserId_Key",
                table: "AppSettings",
                columns: new[] { "OwnerUserId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApOverrides_OwnerUserId_InvoiceNumber",
                table: "ApOverrides",
                columns: new[] { "OwnerUserId", "InvoiceNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_NormalizedEmail",
                table: "Users",
                column: "NormalizedEmail",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropIndex(
                name: "IX_SupplierCurrencyRules_OwnerUserId_SupplierName",
                table: "SupplierCurrencyRules");

            migrationBuilder.DropIndex(
                name: "IX_RecurringAmounts_OwnerUserId_LineItemKey_WeekNumber",
                table: "RecurringAmounts");

            migrationBuilder.DropIndex(
                name: "IX_ImportBatches_OwnerUserId",
                table: "ImportBatches");

            migrationBuilder.DropIndex(
                name: "IX_FxRates_OwnerUserId_Currency",
                table: "FxRates");

            migrationBuilder.DropIndex(
                name: "IX_ForecastSnapshots_OwnerUserId_WeekNumber",
                table: "ForecastSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_ForecastSetups_OwnerUserId",
                table: "ForecastSetups");

            migrationBuilder.DropIndex(
                name: "IX_BcVendors_OwnerUserId_ExternalId",
                table: "BcVendors");

            migrationBuilder.DropIndex(
                name: "IX_BcSalesInvoices_OwnerUserId_ExternalId",
                table: "BcSalesInvoices");

            migrationBuilder.DropIndex(
                name: "IX_BcPurchaseInvoices_OwnerUserId_ExternalId",
                table: "BcPurchaseInvoices");

            migrationBuilder.DropIndex(
                name: "IX_BcGlEntries_OwnerUserId_ExternalId",
                table: "BcGlEntries");

            migrationBuilder.DropIndex(
                name: "IX_BcCustomers_OwnerUserId_ExternalId",
                table: "BcCustomers");

            migrationBuilder.DropIndex(
                name: "IX_ArOverrides_OwnerUserId_InvoiceNumber",
                table: "ArOverrides");

            migrationBuilder.DropIndex(
                name: "IX_AppSettings_OwnerUserId_Key",
                table: "AppSettings");

            migrationBuilder.DropIndex(
                name: "IX_ApOverrides_OwnerUserId_InvoiceNumber",
                table: "ApOverrides");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ValidationResults");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "SupplierCurrencyRules");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "RecurringAmounts");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ManualAdjustments");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "HistoricalWeekStats");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "FxRates");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ForecastSnapshots");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ForecastSetups");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ForecastRuns");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ForecastLines");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ForecastAdjustments");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "BcVendors");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "BcSalesInvoices");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "BcPurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "BcGlEntries");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "BcCustomers");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "BankTransactions");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "BankCategorisationRules");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "AuditEvents");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ArOverrides");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "AppSettings");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ApOverrides");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "ApOpenItems");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierCurrencyRules_SupplierName",
                table: "SupplierCurrencyRules",
                column: "SupplierName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RecurringAmounts_LineItemKey_WeekNumber",
                table: "RecurringAmounts",
                columns: new[] { "LineItemKey", "WeekNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FxRates_Currency",
                table: "FxRates",
                column: "Currency",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastSnapshots_WeekNumber",
                table: "ForecastSnapshots",
                column: "WeekNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcVendors_ExternalId",
                table: "BcVendors",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcSalesInvoices_ExternalId",
                table: "BcSalesInvoices",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcPurchaseInvoices_ExternalId",
                table: "BcPurchaseInvoices",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcGlEntries_ExternalId",
                table: "BcGlEntries",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BcCustomers_ExternalId",
                table: "BcCustomers",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArOverrides_InvoiceNumber",
                table: "ArOverrides",
                column: "InvoiceNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSettings_Key",
                table: "AppSettings",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApOverrides_InvoiceNumber",
                table: "ApOverrides",
                column: "InvoiceNumber",
                unique: true);
        }
    }
}
