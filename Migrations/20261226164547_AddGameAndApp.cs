using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FruitStore.Migrations
{
    /// <inheritdoc />
    public partial class AddGameAndApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GoogleVerification",
                table: "SiteSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GameWinnerId",
                table: "Orders",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppReleases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FileName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    VersionName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    VersionCode = table.Column<long>(type: "bigint", nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Certificate = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Published = table.Column<bool>(type: "bit", nullable: false),
                    Downloads = table.Column<int>(type: "int", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppReleases", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GameAccess",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Allowed = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameAccess", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_GameAccess_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GameChallenges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Seed = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameChallenges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GameChallenges_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GameSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Open = table.Column<bool>(type: "bit", nullable: false),
                    PublicPlay = table.Column<bool>(type: "bit", nullable: false),
                    FriendsPlay = table.Column<bool>(type: "bit", nullable: false),
                    ShowBoard = table.Column<bool>(type: "bit", nullable: false),
                    Rewards = table.Column<bool>(type: "bit", nullable: false),
                    ClosedMessage = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Prize1 = table.Column<int>(type: "int", nullable: false),
                    Prize2 = table.Column<int>(type: "int", nullable: false),
                    Prize3 = table.Column<int>(type: "int", nullable: false),
                    RewardDays = table.Column<int>(type: "int", nullable: false),
                    RemindedWeek = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GameWinners",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Week = table.Column<DateTime>(type: "date", nullable: false),
                    Rank = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    Orders = table.Column<int>(type: "int", nullable: false),
                    Used = table.Column<int>(type: "int", nullable: false),
                    ValidFrom = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ValidUntil = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameWinners", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GameWinners_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GameRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChallengeId = table.Column<int>(type: "int", nullable: true),
                    Week = table.Column<DateTime>(type: "date", nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    Served = table.Column<int>(type: "int", nullable: false),
                    Ticks = table.Column<int>(type: "int", nullable: false),
                    Taps = table.Column<int>(type: "int", nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Excluded = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GameRuns_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GameRuns_GameChallenges_ChallengeId",
                        column: x => x.ChallengeId,
                        principalTable: "GameChallenges",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_GameChallenges_Code",
                table: "GameChallenges",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GameChallenges_UserId",
                table: "GameChallenges",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_GameRuns_ChallengeId_Week_Score",
                table: "GameRuns",
                columns: new[] { "ChallengeId", "Week", "Score" });

            migrationBuilder.CreateIndex(
                name: "IX_GameRuns_Hash_ChallengeId",
                table: "GameRuns",
                columns: new[] { "Hash", "ChallengeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GameRuns_UserId_ChallengeId",
                table: "GameRuns",
                columns: new[] { "UserId", "ChallengeId" });

            migrationBuilder.CreateIndex(
                name: "IX_GameWinners_UserId",
                table: "GameWinners",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_GameWinners_Week_Rank",
                table: "GameWinners",
                columns: new[] { "Week", "Rank" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppReleases");

            migrationBuilder.DropTable(
                name: "GameAccess");

            migrationBuilder.DropTable(
                name: "GameRuns");

            migrationBuilder.DropTable(
                name: "GameSettings");

            migrationBuilder.DropTable(
                name: "GameWinners");

            migrationBuilder.DropTable(
                name: "GameChallenges");

            migrationBuilder.DropColumn(
                name: "GoogleVerification",
                table: "SiteSettings");

            migrationBuilder.DropColumn(
                name: "GameWinnerId",
                table: "Orders");
        }
    }
}
