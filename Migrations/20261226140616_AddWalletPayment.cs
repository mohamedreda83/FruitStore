using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FruitStore.Migrations
{
    /// <inheritdoc />
    public partial class AddWalletPayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PaymentMethod",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "PaymentProofFile",
                table: "Orders",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentRejectReason",
                table: "Orders",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentReviewedAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReviewedBy",
                table: "Orders",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentSender",
                table: "Orders",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaymentStatus",
                table: "Orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaymentSubmittedAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstaPayAddress",
                table: "IntegrationSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WalletEnabled",
                table: "IntegrationSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "WalletHolder",
                table: "IntegrationSettings",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WalletNumber",
                table: "IntegrationSettings",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PaymentMethod",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentProofFile",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentRejectReason",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentReviewedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentReviewedBy",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentSender",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentStatus",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentSubmittedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "InstaPayAddress",
                table: "IntegrationSettings");

            migrationBuilder.DropColumn(
                name: "WalletEnabled",
                table: "IntegrationSettings");

            migrationBuilder.DropColumn(
                name: "WalletHolder",
                table: "IntegrationSettings");

            migrationBuilder.DropColumn(
                name: "WalletNumber",
                table: "IntegrationSettings");
        }
    }
}
