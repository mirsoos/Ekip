using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Ekip.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGamificationBadgesAndMissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "badge",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    icon_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    condition_type = table.Column<int>(type: "integer", nullable: false),
                    trigger_event_type = table.Column<int>(type: "integer", nullable: true),
                    threshold = table.Column<int>(type: "integer", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_badge", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mission",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    recurrence = table.Column<int>(type: "integer", nullable: false),
                    trigger_event_type = table.Column<int>(type: "integer", nullable: false),
                    target_count = table.Column<int>(type: "integer", nullable: false),
                    reward_xp = table.Column<int>(type: "integer", nullable: false),
                    reward_honor = table.Column<int>(type: "integer", nullable: false),
                    reward_badge_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mission", x => x.id);
                    table.ForeignKey(
                        name: "fk_mission_badge_reward_badge_id",
                        column: x => x.reward_badge_id,
                        principalTable: "badge",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "user_badge",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    badge_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unlocked_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    source_reference_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_badge", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_badge_badge_badge_id",
                        column: x => x.badge_id,
                        principalTable: "badge",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_badge_user_account_user_id",
                        column: x => x.user_id,
                        principalTable: "user_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_mission_progress",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mission_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    current_count = table.Column<int>(type: "integer", nullable: false),
                    target_count = table.Column<int>(type: "integer", nullable: false),
                    is_completed = table.Column<bool>(type: "boolean", nullable: false),
                    completed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_claimed = table.Column<bool>(type: "boolean", nullable: false),
                    claimed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_mission_progress", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_mission_progress_mission_mission_id",
                        column: x => x.mission_id,
                        principalTable: "mission",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_user_mission_progress_user_account_user_id",
                        column: x => x.user_id,
                        principalTable: "user_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "badge",
                columns: new[] { "id", "code", "condition_type", "created_at_utc", "description", "icon_key", "is_active", "sort_order", "threshold", "title", "trigger_event_type", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("10000000-0000-7000-8000-000000000001"), "first_ekip_created", 2, new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), "Created your very first Ekip.", "badge_first_ekip", true, 1, 1, "First Spark", 1, null },
                    { new Guid("10000000-0000-7000-8000-000000000002"), "ekip_explorer", 2, new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), "Completed 3 Ekips with the community.", "badge_explorer", true, 2, 3, "Ekip Explorer", 2, null },
                    { new Guid("10000000-0000-7000-8000-000000000003"), "verified_member", 2, new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), "Completed face verification.", "badge_verified", true, 3, 1, "Verified Member", 12, null },
                    { new Guid("10000000-0000-7000-8000-000000000004"), "rising_star", 3, new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), "Reached Level 3.", "badge_rising_star", true, 4, 3, "Rising Star", null, null }
                });

            migrationBuilder.InsertData(
                table: "mission",
                columns: new[] { "id", "code", "created_at_utc", "description", "is_active", "recurrence", "reward_badge_id", "reward_honor", "reward_xp", "sort_order", "target_count", "title", "trigger_event_type", "updated_at_utc" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-7000-8000-000000000001"), "daily_create_ekip", new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), "Create an Ekip today.", true, 2, null, 10, 25, 1, 1, "Daily Host", 1, null },
                    { new Guid("20000000-0000-7000-8000-000000000002"), "weekly_complete_ekip", new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), "Complete 2 Ekips this week.", true, 3, null, 40, 100, 2, 2, "Weekend Gatherer", 2, null },
                    { new Guid("20000000-0000-7000-8000-000000000003"), "onetime_face_verify", new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), "Complete face verification to earn a trusted badge.", true, 1, new Guid("10000000-0000-7000-8000-000000000003"), 25, 50, 3, 1, "Verify Your Identity", 12, null }
                });

            migrationBuilder.CreateIndex(
                name: "ix_badge_code",
                table: "badge",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_badge_is_active_sort_order",
                table: "badge",
                columns: new[] { "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_mission_code",
                table: "mission",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_mission_is_active_sort_order",
                table: "mission",
                columns: new[] { "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_mission_is_active_trigger_event_type",
                table: "mission",
                columns: new[] { "is_active", "trigger_event_type" });

            migrationBuilder.CreateIndex(
                name: "ix_mission_reward_badge_id",
                table: "mission",
                column: "reward_badge_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_badge_badge_id",
                table: "user_badge",
                column: "badge_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_badge_user_id_badge_id",
                table: "user_badge",
                columns: new[] { "user_id", "badge_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_user_badge_user_id_unlocked_at_utc",
                table: "user_badge",
                columns: new[] { "user_id", "unlocked_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_user_mission_progress_mission_id",
                table: "user_mission_progress",
                column: "mission_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_mission_progress_user_id_is_completed_is_claimed",
                table: "user_mission_progress",
                columns: new[] { "user_id", "is_completed", "is_claimed" });

            migrationBuilder.CreateIndex(
                name: "ix_user_mission_progress_user_id_mission_id_period_key",
                table: "user_mission_progress",
                columns: new[] { "user_id", "mission_id", "period_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "user_badge");

            migrationBuilder.DropTable(
                name: "user_mission_progress");

            migrationBuilder.DropTable(
                name: "mission");

            migrationBuilder.DropTable(
                name: "badge");
        }
    }
}
