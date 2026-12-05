using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RepFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SoftDeleteMonths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingPeriods_HouseId_ReferenceMonth",
                table: "BillingPeriods");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedAt",
                table: "BillingPeriods",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DeletedByUserId",
                table: "BillingPeriods",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPeriods_HouseId_ReferenceMonth",
                table: "BillingPeriods",
                columns: new[] { "HouseId", "ReferenceMonth" },
                unique: true,
                filter: "\"DeletedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BillingPeriods_HouseId_ReferenceMonth",
                table: "BillingPeriods");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "BillingPeriods");

            migrationBuilder.DropColumn(
                name: "DeletedByUserId",
                table: "BillingPeriods");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPeriods_HouseId_ReferenceMonth",
                table: "BillingPeriods",
                columns: new[] { "HouseId", "ReferenceMonth" },
                unique: true);
        }
    }
}
