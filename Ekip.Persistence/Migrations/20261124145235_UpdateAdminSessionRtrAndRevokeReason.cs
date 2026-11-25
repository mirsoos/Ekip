using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateAdminSessionRtrAndRevokeReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "previous_refresh_token_hash",
                table: "admin_session",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "revoked_reason",
                table: "admin_session",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_admin_session_previous_refresh_token_hash",
                table: "admin_session",
                column: "previous_refresh_token_hash",
                unique: true,
                filter: "previous_refresh_token_hash IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_admin_session_previous_refresh_token_hash",
                table: "admin_session");

            migrationBuilder.DropColumn(
                name: "previous_refresh_token_hash",
                table: "admin_session");

            migrationBuilder.DropColumn(
                name: "revoked_reason",
                table: "admin_session");
        }
    }
}
