using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DynamicForecastHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImportArchiveIsLive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ArchivedAt",
                table: "ImportBatches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CashflowSnapshotJson",
                table: "ImportBatches",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "ImportBatches",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "ForecastRuns",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "BcVendors",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "BcSalesInvoices",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "BcPurchaseInvoices",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "BcGlEntries",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "BcCustomers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "ArOpenItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLive",
                table: "ApOpenItems",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_BcVendors_OwnerUserId_ExternalId",
                table: "BcVendors",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true,
                filter: "\"IsLive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_BcSalesInvoices_OwnerUserId_ExternalId",
                table: "BcSalesInvoices",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true,
                filter: "\"IsLive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_BcPurchaseInvoices_OwnerUserId_ExternalId",
                table: "BcPurchaseInvoices",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true,
                filter: "\"IsLive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_BcGlEntries_OwnerUserId_ExternalId",
                table: "BcGlEntries",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true,
                filter: "\"IsLive\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "IX_BcCustomers_OwnerUserId_ExternalId",
                table: "BcCustomers",
                columns: new[] { "OwnerUserId", "ExternalId" },
                unique: true,
                filter: "\"IsLive\" = TRUE");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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

            migrationBuilder.DropColumn(
                name: "ArchivedAt",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "CashflowSnapshotJson",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "ImportBatches");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "ForecastRuns");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "BcVendors");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "BcSalesInvoices");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "BcPurchaseInvoices");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "BcGlEntries");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "BcCustomers");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "IsLive",
                table: "ApOpenItems");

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
        }
    }
}
