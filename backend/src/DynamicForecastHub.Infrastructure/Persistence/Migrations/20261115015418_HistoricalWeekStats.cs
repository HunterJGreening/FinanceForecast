using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DynamicForecastHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HistoricalWeekStats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HistoricalWeekStats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PartyExternalId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PartyName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Flow = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    WeekNumber = table.Column<int>(type: "integer", nullable: false),
                    AverageAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ObservationCount = table.Column<int>(type: "integer", nullable: false),
                    YearCount = table.Column<int>(type: "integer", nullable: false),
                    LookbackStart = table.Column<DateOnly>(type: "date", nullable: false),
                    LookbackEnd = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HistoricalWeekStats", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HistoricalWeekStats_Flow_WeekNumber_PartyExternalId",
                table: "HistoricalWeekStats",
                columns: new[] { "Flow", "WeekNumber", "PartyExternalId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HistoricalWeekStats");
        }
    }
}
