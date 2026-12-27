using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFaceVerificationAndVerifiedFaceAsset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "verified_face_asset_id",
                table: "user_account",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "face_verification_attempt",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    avatar_asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    selfie_asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_avatar_re_verification = table.Column<bool>(type: "boolean", nullable: false),
                    similarity_score = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: true),
                    liveness_score = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    processed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_face_verification_attempt", x => x.id);
                    table.ForeignKey(
                        name: "fk_face_verification_attempt_user_account_user_id",
                        column: x => x.user_id,
                        principalTable: "user_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_face_verification_attempt_user_id",
                table: "face_verification_attempt",
                column: "user_id",
                unique: true,
                filter: "status = 1");

            migrationBuilder.CreateIndex(
                name: "ix_face_verification_attempt_user_id_id",
                table: "face_verification_attempt",
                columns: new[] { "user_id", "id" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "face_verification_attempt");

            migrationBuilder.DropColumn(
                name: "verified_face_asset_id",
                table: "user_account");
        }
    }
}
