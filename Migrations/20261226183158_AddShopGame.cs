using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FruitStore.Migrations
{
    /// <inheritdoc />
    public partial class AddShopGame : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GameRuns_ChallengeId_Week_Score",
                table: "GameRuns");

            migrationBuilder.AddColumn<byte>(
                name: "Mode",
                table: "GameWinners",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PrizeFrom",
                table: "GameSettings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "PrizeMode",
                table: "GameSettings",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<bool>(
                name: "QuickPlay",
                table: "GameSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShopPlay",
                table: "GameSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<byte>(
                name: "Mode",
                table: "GameRuns",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<byte>(
                name: "Mode",
                table: "GameChallenges",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.CreateIndex(
                name: "IX_GameRuns_ChallengeId",
                table: "GameRuns",
                column: "ChallengeId");

            migrationBuilder.CreateIndex(
                name: "IX_GameRuns_Mode_ChallengeId_Week_Score",
                table: "GameRuns",
                columns: new[] { "Mode", "ChallengeId", "Week", "Score" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GameRuns_ChallengeId",
                table: "GameRuns");

            migrationBuilder.DropIndex(
                name: "IX_GameRuns_Mode_ChallengeId_Week_Score",
                table: "GameRuns");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "GameWinners");

            migrationBuilder.DropColumn(
                name: "PrizeFrom",
                table: "GameSettings");

            migrationBuilder.DropColumn(
                name: "PrizeMode",
                table: "GameSettings");

            migrationBuilder.DropColumn(
                name: "QuickPlay",
                table: "GameSettings");

            migrationBuilder.DropColumn(
                name: "ShopPlay",
                table: "GameSettings");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "GameRuns");

            migrationBuilder.DropColumn(
                name: "Mode",
                table: "GameChallenges");

            migrationBuilder.CreateIndex(
                name: "IX_GameRuns_ChallengeId_Week_Score",
                table: "GameRuns",
                columns: new[] { "ChallengeId", "Week", "Score" });
        }
    }
}
