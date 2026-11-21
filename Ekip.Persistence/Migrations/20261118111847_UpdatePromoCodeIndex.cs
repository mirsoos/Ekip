using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdatePromoCodeIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_abuse_report_idempotency_key",
                table: "abuse_report");

            migrationBuilder.DropIndex(
                name: "ix_abuse_report_reporter_id",
                table: "abuse_report");

            migrationBuilder.CreateIndex(
                name: "ix_abuse_report_reporter_id_idempotency_key",
                table: "abuse_report",
                columns: new[] { "reporter_id", "idempotency_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_abuse_report_reporter_id_idempotency_key",
                table: "abuse_report");

            migrationBuilder.CreateIndex(
                name: "ix_abuse_report_idempotency_key",
                table: "abuse_report",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_abuse_report_reporter_id",
                table: "abuse_report",
                column: "reporter_id");
        }
    }
}
