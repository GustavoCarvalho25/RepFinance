using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RepFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddImportedMonths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsImported",
                table: "BillingPeriods",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsImported",
                table: "BillingPeriods");
        }
    }
}
