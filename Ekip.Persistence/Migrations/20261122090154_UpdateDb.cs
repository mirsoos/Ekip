using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateDb : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_ticket_user_id_created_at_utc",
                table: "ticket");

            migrationBuilder.DropIndex(
                name: "ix_ai_message_ai_conversation_id_created_at_utc",
                table: "ai_message");

            migrationBuilder.DropIndex(
                name: "ix_ai_message_idempotency_key",
                table: "ai_message");

            migrationBuilder.DropIndex(
                name: "ix_ai_conversation_is_memory_extracted",
                table: "ai_conversation");

            migrationBuilder.DropIndex(
                name: "ix_ai_conversation_user_id_updated_at_utc",
                table: "ai_conversation");

            migrationBuilder.AddColumn<DateTime>(
                name: "last_activity_at_utc",
                table: "ai_conversation",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "ix_ticket_user_id_id",
                table: "ticket",
                columns: new[] { "user_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_ai_message_ai_conversation_id_id",
                table: "ai_message",
                columns: new[] { "ai_conversation_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_ai_message_ai_conversation_id_idempotency_key_sent_by_user",
                table: "ai_message",
                columns: new[] { "ai_conversation_id", "idempotency_key", "sent_by_user" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ai_conversation_is_memory_extracted",
                table: "ai_conversation",
                column: "is_memory_extracted",
                filter: "is_memory_extracted = false AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_ai_conversation_user_id_last_activity_at_utc_id",
                table: "ai_conversation",
                columns: new[] { "user_id", "last_activity_at_utc", "id" },
                filter: "is_deleted = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_ticket_user_id_id",
                table: "ticket");

            migrationBuilder.DropIndex(
                name: "ix_ai_message_ai_conversation_id_id",
                table: "ai_message");

            migrationBuilder.DropIndex(
                name: "ix_ai_message_ai_conversation_id_idempotency_key_sent_by_user",
                table: "ai_message");

            migrationBuilder.DropIndex(
                name: "ix_ai_conversation_is_memory_extracted",
                table: "ai_conversation");

            migrationBuilder.DropIndex(
                name: "ix_ai_conversation_user_id_last_activity_at_utc_id",
                table: "ai_conversation");

            migrationBuilder.DropColumn(
                name: "last_activity_at_utc",
                table: "ai_conversation");

            migrationBuilder.CreateIndex(
                name: "ix_ticket_user_id_created_at_utc",
                table: "ticket",
                columns: new[] { "user_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ai_message_ai_conversation_id_created_at_utc",
                table: "ai_message",
                columns: new[] { "ai_conversation_id", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_ai_message_idempotency_key",
                table: "ai_message",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ai_conversation_is_memory_extracted",
                table: "ai_conversation",
                column: "is_memory_extracted",
                filter: "is_memory_extracted = false");

            migrationBuilder.CreateIndex(
                name: "ix_ai_conversation_user_id_updated_at_utc",
                table: "ai_conversation",
                columns: new[] { "user_id", "updated_at_utc" });
        }
    }
}
