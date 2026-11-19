using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DynamicForecastHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ForecastLineWeeklyFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ForecastLines_ForecastRunId_Scenario_HorizonDays_Category",
                table: "ForecastLines");

            migrationBuilder.AddColumn<string>(
                name: "Flow",
                table: "ForecastLines",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "InvoiceNumber",
                table: "ForecastLines",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PartyName",
                table: "ForecastLines",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "WeekNumber",
                table: "ForecastLines",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ForecastLines_ForecastRunId_Scenario_WeekNumber_Flow",
                table: "ForecastLines",
                columns: new[] { "ForecastRunId", "Scenario", "WeekNumber", "Flow" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ForecastLines_ForecastRunId_Scenario_WeekNumber_Flow",
                table: "ForecastLines");

            migrationBuilder.DropColumn(
                name: "Flow",
                table: "ForecastLines");

            migrationBuilder.DropColumn(
                name: "InvoiceNumber",
                table: "ForecastLines");

            migrationBuilder.DropColumn(
                name: "PartyName",
                table: "ForecastLines");

            migrationBuilder.DropColumn(
                name: "WeekNumber",
                table: "ForecastLines");

            migrationBuilder.CreateIndex(
                name: "IX_ForecastLines_ForecastRunId_Scenario_HorizonDays_Category",
                table: "ForecastLines",
                columns: new[] { "ForecastRunId", "Scenario", "HorizonDays", "Category" });
        }
    }
}
