using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UpgradeMultiCurrencyWalletAndPaymentExpiration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "pk_user_wallet",
                table: "user_wallet");

            migrationBuilder.DropIndex(
                name: "ix_payment_transaction_user_id_created_at_utc",
                table: "payment_transaction");

            migrationBuilder.AddColumn<Guid>(
                name: "wallet_id",
                table: "wallet_ledger",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "id",
                table: "user_wallet",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "user_wallet",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_default",
                table: "user_wallet",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "label",
                table: "user_wallet",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "expires_at_utc",
                table: "payment_transaction",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "wallet_id",
                table: "payment_transaction",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "pk_user_wallet",
                table: "user_wallet",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_wallet_ledger_wallet_id_id",
                table: "wallet_ledger",
                columns: new[] { "wallet_id", "id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_user_wallet_user_id",
                table: "user_wallet",
                column: "user_id",
                unique: true,
                filter: "is_default = true");

            migrationBuilder.CreateIndex(
                name: "ix_user_wallet_user_id_currency",
                table: "user_wallet",
                columns: new[] { "user_id", "currency" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_wallet_user_id_is_active",
                table: "user_wallet",
                columns: new[] { "user_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_payment_transaction_expires_at_utc",
                table: "payment_transaction",
                column: "expires_at_utc",
                filter: "status = 1 AND expires_at_utc IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_payment_transaction_user_id_id",
                table: "payment_transaction",
                columns: new[] { "user_id", "id" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_payment_transaction_wallet_id",
                table: "payment_transaction",
                column: "wallet_id");

            migrationBuilder.AddForeignKey(
                name: "fk_payment_transaction_user_wallet_wallet_id",
                table: "payment_transaction",
                column: "wallet_id",
                principalTable: "user_wallet",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_wallet_ledger_user_wallet_wallet_id",
                table: "wallet_ledger",
                column: "wallet_id",
                principalTable: "user_wallet",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_payment_transaction_user_wallet_wallet_id",
                table: "payment_transaction");

            migrationBuilder.DropForeignKey(
                name: "fk_wallet_ledger_user_wallet_wallet_id",
                table: "wallet_ledger");

            migrationBuilder.DropIndex(
                name: "ix_wallet_ledger_wallet_id_id",
                table: "wallet_ledger");

            migrationBuilder.DropPrimaryKey(
                name: "pk_user_wallet",
                table: "user_wallet");

            migrationBuilder.DropIndex(
                name: "ix_user_wallet_user_id",
                table: "user_wallet");

            migrationBuilder.DropIndex(
                name: "ix_user_wallet_user_id_currency",
                table: "user_wallet");

            migrationBuilder.DropIndex(
                name: "ix_user_wallet_user_id_is_active",
                table: "user_wallet");

            migrationBuilder.DropIndex(
                name: "ix_payment_transaction_expires_at_utc",
                table: "payment_transaction");

            migrationBuilder.DropIndex(
                name: "ix_payment_transaction_user_id_id",
                table: "payment_transaction");

            migrationBuilder.DropIndex(
                name: "ix_payment_transaction_wallet_id",
                table: "payment_transaction");

            migrationBuilder.DropColumn(
                name: "wallet_id",
                table: "wallet_ledger");

            migrationBuilder.DropColumn(
                name: "id",
                table: "user_wallet");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "user_wallet");

            migrationBuilder.DropColumn(
                name: "is_default",
                table: "user_wallet");

            migrationBuilder.DropColumn(
                name: "label",
                table: "user_wallet");

            migrationBuilder.DropColumn(
                name: "expires_at_utc",
                table: "payment_transaction");

            migrationBuilder.DropColumn(
                name: "wallet_id",
                table: "payment_transaction");

            migrationBuilder.AddPrimaryKey(
                name: "pk_user_wallet",
                table: "user_wallet",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_transaction_user_id_created_at_utc",
                table: "payment_transaction",
                columns: new[] { "user_id", "created_at_utc" });
        }
    }
}
