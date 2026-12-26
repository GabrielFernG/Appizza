using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Appizza.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase8ReportingProjections : Migration
    {
        private static readonly string[] BusinessDateColumns = ["establishment_id", "business_date"];
        private static readonly string[] MetricColumns = ["establishment_id", "business_date", "metric_key"];
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "reporting");

            migrationBuilder.CreateTable(
                name: "daily_projection",
                schema: "reporting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    establishment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    metric_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    source_watermark = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_projection", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_daily_projection_establishment_id_business_date",
                schema: "reporting",
                table: "daily_projection",
                columns: BusinessDateColumns);

            migrationBuilder.CreateIndex(
                name: "ix_daily_projection_establishment_id_business_date_metric_key",
                schema: "reporting",
                table: "daily_projection",
                columns: MetricColumns,
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "daily_projection",
                schema: "reporting");
        }
    }
}
