using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AwakenFit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProgression : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "MaxSpeedKmh",
                table: "Sports",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Muscles",
                table: "Sports",
                type: "character varying(400)",
                maxLength: 400,
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "ProgressAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Xp = table.Column<long>(type: "bigint", nullable: false),
                    StatProgress = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    BonusPoints = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Actor = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgressAdjustments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StatAllocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Points = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatAllocations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserProfiles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Bio = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FavoriteSportIds = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    AvatarPath = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Visibility = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserProfiles", x => x.UserId);
                });

            migrationBuilder.CreateTable(
                name: "UserProgress",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TotalXp = table.Column<long>(type: "bigint", nullable: false),
                    TrainingProgress = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Allocated = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    BonusPoints = table.Column<int>(type: "integer", nullable: false),
                    ResetAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AcknowledgedLevel = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserProgress", x => x.UserId);
                });

            migrationBuilder.CreateTable(
                name: "WorkoutRewards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkoutId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Counted = table.Column<bool>(type: "boolean", nullable: false),
                    HeldReason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Points = table.Column<double>(type: "double precision", nullable: false),
                    FatigueMultiplier = table.Column<double>(type: "double precision", nullable: false),
                    RecoveryMultiplier = table.Column<double>(type: "double precision", nullable: false),
                    BonusXp = table.Column<int>(type: "integer", nullable: false),
                    XpBeforeCap = table.Column<long>(type: "bigint", nullable: false),
                    Xp = table.Column<long>(type: "bigint", nullable: false),
                    StatProgress = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Contributions = table.Column<string>(type: "text", nullable: false),
                    Records = table.Column<string>(type: "text", nullable: false),
                    MuscleLoads = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ComputedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkoutRewards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkoutRewards_Workouts_WorkoutId",
                        column: x => x.WorkoutId,
                        principalTable: "Workouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgressAdjustments_UserId",
                table: "ProgressAdjustments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_StatAllocations_UserId",
                table: "StatAllocations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutRewards_UserId_StartedAt",
                table: "WorkoutRewards",
                columns: new[] { "UserId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutRewards_WorkoutId",
                table: "WorkoutRewards",
                column: "WorkoutId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgressAdjustments");

            migrationBuilder.DropTable(
                name: "StatAllocations");

            migrationBuilder.DropTable(
                name: "UserProfiles");

            migrationBuilder.DropTable(
                name: "UserProgress");

            migrationBuilder.DropTable(
                name: "WorkoutRewards");

            migrationBuilder.DropColumn(
                name: "MaxSpeedKmh",
                table: "Sports");

            migrationBuilder.DropColumn(
                name: "Muscles",
                table: "Sports");
        }
    }
}
