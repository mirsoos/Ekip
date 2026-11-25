using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSavedEkipAndTrendQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_city_trend_snapshot_city_id_created_at_utc_rank",
                table: "city_trend_snapshot");

            migrationBuilder.CreateIndex(
                name: "ix_saved_ekip_user_id_id",
                table: "saved_ekip",
                columns: new[] { "user_id", "id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_city_trend_snapshot_city_id_created_at_utc_rank",
                table: "city_trend_snapshot",
                columns: new[] { "city_id", "created_at_utc", "rank" },
                descending: new[] { false, true, false });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_saved_ekip_user_id_id",
                table: "saved_ekip");

            migrationBuilder.DropIndex(
                name: "ix_city_trend_snapshot_city_id_created_at_utc_rank",
                table: "city_trend_snapshot");

            migrationBuilder.CreateIndex(
                name: "ix_city_trend_snapshot_city_id_created_at_utc_rank",
                table: "city_trend_snapshot",
                columns: new[] { "city_id", "created_at_utc", "rank" });
        }
    }
}
