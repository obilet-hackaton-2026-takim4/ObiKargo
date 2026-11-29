using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ObiKargo.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class StoreReceiverEmailAndEmailStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "ConfirmationEmailStatus",
                table: "Orders",
                type: "tinyint",
                maxLength: 32,
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<string>(
                name: "ReceiverEmail",
                table: "Orders",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConfirmationEmailStatus",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ReceiverEmail",
                table: "Orders");
        }
    }
}
