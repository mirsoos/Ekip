using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateEkipIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_ekip_city_id_lifecycle_status_moderation_status_event_date_",
                table: "ekip");

            migrationBuilder.DropIndex(
                name: "ix_ekip_public_map_point",
                table: "ekip");

            migrationBuilder.CreateIndex(
                name: "ix_ekip_city_id_event_date_time_utc_id",
                table: "ekip",
                columns: new[] { "city_id", "event_date_time_utc", "id" },
                filter: "is_deleted = false AND lifecycle_status IN (2, 3) AND moderation_status = 2");

            migrationBuilder.CreateIndex(
                name: "ix_ekip_public_map_point",
                table: "ekip",
                column: "public_map_point",
                filter: "is_deleted = false AND lifecycle_status IN (2, 3) AND moderation_status = 2")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_ekip_city_id_event_date_time_utc_id",
                table: "ekip");

            migrationBuilder.DropIndex(
                name: "ix_ekip_public_map_point",
                table: "ekip");

            migrationBuilder.CreateIndex(
                name: "ix_ekip_city_id_lifecycle_status_moderation_status_event_date_",
                table: "ekip",
                columns: new[] { "city_id", "lifecycle_status", "moderation_status", "event_date_time_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ekip_public_map_point",
                table: "ekip",
                column: "public_map_point")
                .Annotation("Npgsql:IndexMethod", "gist");
        }
    }
}
