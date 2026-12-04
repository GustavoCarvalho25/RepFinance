using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RepFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSplitRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "FixedAmount",
                table: "Occupancies",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Weight",
                table: "Occupancies",
                type: "numeric(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Settings_BillsRule",
                table: "BillingPeriods",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Equal"); // existing months: bills split equally, as before

            migrationBuilder.AddColumn<string>(
                name: "Settings_RentRule",
                table: "BillingPeriods",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "RoomScore"); // existing months: the república rule, as before
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FixedAmount",
                table: "Occupancies");

            migrationBuilder.DropColumn(
                name: "Weight",
                table: "Occupancies");

            migrationBuilder.DropColumn(
                name: "Settings_BillsRule",
                table: "BillingPeriods");

            migrationBuilder.DropColumn(
                name: "Settings_RentRule",
                table: "BillingPeriods");
        }
    }
}
