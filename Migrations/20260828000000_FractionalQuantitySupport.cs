using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FruitStore.Migrations
{
    /// <inheritdoc />
    public partial class FractionalQuantitySupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Products.StockQuantity: int -> decimal(18,3) so stock can be tracked
            // in fractional units (e.g. 12.5 kg remaining).
            migrationBuilder.AlterColumn<decimal>(
                name: "StockQuantity",
                table: "Products",
                type: "decimal(18,3)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            // OrderItems.Quantity: int -> decimal(18,3) so an order can record
            // a fractional weight/quantity purchased (e.g. 1.5 kg).
            migrationBuilder.AlterColumn<decimal>(
                name: "Quantity",
                table: "OrderItems",
                type: "decimal(18,3)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            // Optional map-picked coordinates for saved addresses.
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "Addresses",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "Addresses",
                type: "float",
                nullable: true);

            // Optional map-picked coordinates for an order's shipping address.
            migrationBuilder.AddColumn<double>(
                name: "ShippingLatitude",
                table: "Orders",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ShippingLongitude",
                table: "Orders",
                type: "float",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "ShippingLongitude", table: "Orders");
            migrationBuilder.DropColumn(name: "ShippingLatitude", table: "Orders");
            migrationBuilder.DropColumn(name: "Longitude", table: "Addresses");
            migrationBuilder.DropColumn(name: "Latitude", table: "Addresses");

            migrationBuilder.AlterColumn<int>(
                name: "Quantity",
                table: "OrderItems",
                type: "int",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,3)");

            migrationBuilder.AlterColumn<int>(
                name: "StockQuantity",
                table: "Products",
                type: "int",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,3)");
        }
    }
}
