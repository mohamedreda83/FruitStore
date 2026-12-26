using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FruitStore.Migrations
{
    /// <inheritdoc />
    public partial class AddAdminDevices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // FCM tokens of the phones running the admin app (push notifications while the app is closed).
            migrationBuilder.CreateTable(
                name: "AdminDevices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Token = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminDevices", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminDevices_Token",
                table: "AdminDevices",
                column: "Token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AdminDevices");
        }
    }
}
