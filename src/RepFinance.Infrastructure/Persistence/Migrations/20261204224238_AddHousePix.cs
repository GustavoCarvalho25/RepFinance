using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RepFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHousePix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PixCity",
                table: "Houses",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PixKey",
                table: "Houses",
                type: "character varying(77)",
                maxLength: 77,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PixReceiverName",
                table: "Houses",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PixCity",
                table: "Houses");

            migrationBuilder.DropColumn(
                name: "PixKey",
                table: "Houses");

            migrationBuilder.DropColumn(
                name: "PixReceiverName",
                table: "Houses");
        }
    }
}
