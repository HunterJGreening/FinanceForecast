using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DynamicForecastHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UxSimplificationArFxCountry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LineItemKey",
                table: "ArOverrides",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "ArOpenItems",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "ArOpenItems",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FxRateToAud",
                table: "ArOpenItems",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FxStatus",
                table: "ArOpenItems",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LineItemKey",
                table: "ArOpenItems",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OutstandingAud",
                table: "ArOpenItems",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "ApOpenItems",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LineItemKey",
                table: "ArOverrides");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "FxRateToAud",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "FxStatus",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "LineItemKey",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "OutstandingAud",
                table: "ArOpenItems");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "ApOpenItems");
        }
    }
}
