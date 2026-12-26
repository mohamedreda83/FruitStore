using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FruitStore.Migrations
{
    /// <inheritdoc />
    public partial class FreeDeliveryPromo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Site-wide free-delivery promotional window (Settings page).
            migrationBuilder.AddColumn<bool>(
                name: "FreeDeliveryEnabled",
                table: "SiteSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "FreeDeliveryStartUtc",
                table: "SiteSettings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FreeDeliveryEndUtc",
                table: "SiteSettings",
                type: "datetime2",
                nullable: true);

            // Records how a given order got free/discounted delivery, if at all:
            // "Coupon" or "Promo" (site-wide window), null if delivery was charged.
            migrationBuilder.AddColumn<string>(
                name: "FreeDeliverySource",
                table: "Orders",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "FreeDeliverySource", table: "Orders");
            migrationBuilder.DropColumn(name: "FreeDeliveryEndUtc", table: "SiteSettings");
            migrationBuilder.DropColumn(name: "FreeDeliveryStartUtc", table: "SiteSettings");
            migrationBuilder.DropColumn(name: "FreeDeliveryEnabled", table: "SiteSettings");
        }
    }
}
