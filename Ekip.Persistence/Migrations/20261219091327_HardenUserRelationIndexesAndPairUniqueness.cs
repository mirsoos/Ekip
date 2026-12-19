using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenUserRelationIndexesAndPairUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_user_relation_receiver_id_status",
                table: "user_relation");

            migrationBuilder.DropIndex(
                name: "ix_user_relation_requester_id_receiver_id",
                table: "user_relation");

            migrationBuilder.DropIndex(
                name: "ix_user_relation_requester_id_status",
                table: "user_relation");

            migrationBuilder.AddColumn<Guid>(
                name: "pair_user_a",
                table: "user_relation",
                type: "uuid",
                nullable: false,
                computedColumnSql: "LEAST(requester_id, receiver_id)",
                stored: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pair_user_b",
                table: "user_relation",
                type: "uuid",
                nullable: false,
                computedColumnSql: "GREATEST(requester_id, receiver_id)",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_relation_pair_user_a_pair_user_b",
                table: "user_relation",
                columns: new[] { "pair_user_a", "pair_user_b" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_relation_receiver_id_status_updated_at_utc_id",
                table: "user_relation",
                columns: new[] { "receiver_id", "status", "updated_at_utc", "id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_user_relation_requester_id_status_updated_at_utc_id",
                table: "user_relation",
                columns: new[] { "requester_id", "status", "updated_at_utc", "id" },
                descending: new[] { false, false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_user_relation_pair_user_a_pair_user_b",
                table: "user_relation");

            migrationBuilder.DropIndex(
                name: "ix_user_relation_receiver_id_status_updated_at_utc_id",
                table: "user_relation");

            migrationBuilder.DropIndex(
                name: "ix_user_relation_requester_id_status_updated_at_utc_id",
                table: "user_relation");

            migrationBuilder.DropColumn(
                name: "pair_user_a",
                table: "user_relation");

            migrationBuilder.DropColumn(
                name: "pair_user_b",
                table: "user_relation");

            migrationBuilder.CreateIndex(
                name: "ix_user_relation_receiver_id_status",
                table: "user_relation",
                columns: new[] { "receiver_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_user_relation_requester_id_receiver_id",
                table: "user_relation",
                columns: new[] { "requester_id", "receiver_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_relation_requester_id_status",
                table: "user_relation",
                columns: new[] { "requester_id", "status" });
        }
    }
}
