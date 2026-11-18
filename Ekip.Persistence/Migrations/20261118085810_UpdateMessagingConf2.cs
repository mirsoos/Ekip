using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpdateMessagingConf2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_conversation_ekip_id",
                table: "conversation");

            migrationBuilder.DropIndex(
                name: "ix_conversation_last_message_at_utc",
                table: "conversation");

            migrationBuilder.DropIndex(
                name: "ix_conversation_participant_one_id_participant_two_id",
                table: "conversation");

            migrationBuilder.DropIndex(
                name: "ix_chat_message_conversation_id_id",
                table: "chat_message");

            migrationBuilder.DropIndex(
                name: "ix_chat_message_conversation_id_is_pinned",
                table: "chat_message");

            migrationBuilder.DropIndex(
                name: "ix_chat_message_idempotency_key",
                table: "chat_message");

            migrationBuilder.DropIndex(
                name: "ix_chat_message_sender_id",
                table: "chat_message");

            migrationBuilder.CreateIndex(
                name: "ix_conversation_ekip_id",
                table: "conversation",
                column: "ekip_id",
                unique: true,
                filter: "ekip_id IS NOT NULL AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_conversation_last_message_at_utc",
                table: "conversation",
                column: "last_message_at_utc",
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_conversation_participant_one_id_participant_two_id",
                table: "conversation",
                columns: new[] { "participant_one_id", "participant_two_id" },
                unique: true,
                filter: "participant_one_id IS NOT NULL AND participant_two_id IS NOT NULL AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_conversation_id_id",
                table: "chat_message",
                columns: new[] { "conversation_id", "id" },
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_conversation_id_is_pinned",
                table: "chat_message",
                columns: new[] { "conversation_id", "is_pinned" },
                filter: "is_pinned = true AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_sender_id_idempotency_key",
                table: "chat_message",
                columns: new[] { "sender_id", "idempotency_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_conversation_ekip_id",
                table: "conversation");

            migrationBuilder.DropIndex(
                name: "ix_conversation_last_message_at_utc",
                table: "conversation");

            migrationBuilder.DropIndex(
                name: "ix_conversation_participant_one_id_participant_two_id",
                table: "conversation");

            migrationBuilder.DropIndex(
                name: "ix_chat_message_conversation_id_id",
                table: "chat_message");

            migrationBuilder.DropIndex(
                name: "ix_chat_message_conversation_id_is_pinned",
                table: "chat_message");

            migrationBuilder.DropIndex(
                name: "ix_chat_message_sender_id_idempotency_key",
                table: "chat_message");

            migrationBuilder.CreateIndex(
                name: "ix_conversation_ekip_id",
                table: "conversation",
                column: "ekip_id",
                unique: true,
                filter: "ekip_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_conversation_last_message_at_utc",
                table: "conversation",
                column: "last_message_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_conversation_participant_one_id_participant_two_id",
                table: "conversation",
                columns: new[] { "participant_one_id", "participant_two_id" },
                unique: true,
                filter: "participant_one_id IS NOT NULL AND participant_two_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_conversation_id_id",
                table: "chat_message",
                columns: new[] { "conversation_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_conversation_id_is_pinned",
                table: "chat_message",
                columns: new[] { "conversation_id", "is_pinned" },
                filter: "is_pinned = true");

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_idempotency_key",
                table: "chat_message",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_chat_message_sender_id",
                table: "chat_message",
                column: "sender_id");
        }
    }
}
