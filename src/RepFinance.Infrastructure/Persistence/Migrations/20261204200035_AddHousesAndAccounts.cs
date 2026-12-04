using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RepFinance.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHousesAndAccounts : Migration
    {
        /// <summary>Fixed id of the house that receives the data created before houses existed.</summary>
        private static readonly Guid ExistingDataHouseId = new("0190f000-0000-7000-8000-00000000c0de");

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ImportRules_Pattern",
                table: "ImportRules");

            migrationBuilder.DropIndex(
                name: "IX_BillingPeriods_ReferenceMonth",
                table: "BillingPeriods");

            migrationBuilder.AddColumn<Guid>(
                name: "HouseId",
                table: "Rooms",
                type: "uuid",
                nullable: false,
                defaultValue: ExistingDataHouseId); // existing rows go to the house created below

            migrationBuilder.AddColumn<Guid>(
                name: "HouseId",
                table: "Residents",
                type: "uuid",
                nullable: false,
                defaultValue: ExistingDataHouseId); // existing rows go to the house created below

            migrationBuilder.AddColumn<Guid>(
                name: "HouseId",
                table: "RecurringExpenses",
                type: "uuid",
                nullable: false,
                defaultValue: ExistingDataHouseId); // existing rows go to the house created below

            migrationBuilder.AddColumn<Guid>(
                name: "HouseId",
                table: "ImportRules",
                type: "uuid",
                nullable: false,
                defaultValue: ExistingDataHouseId); // existing rows go to the house created below

            migrationBuilder.AddColumn<Guid>(
                name: "HouseId",
                table: "BillingPeriods",
                type: "uuid",
                nullable: false,
                defaultValue: ExistingDataHouseId); // existing rows go to the house created below

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsPlatformAdmin = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Houses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Houses", x => x.Id);
                });

            // The data that existed before houses (one house only) becomes the first house. The first account
            // created afterwards becomes its treasurer (see /api/auth/register). A new, empty database gets no house.
            migrationBuilder.Sql($"""
                INSERT INTO "Houses" ("Id", "Name", "Slug", "CreatedAt")
                SELECT '{ExistingDataHouseId}', 'Minha casa', 'minha-casa', now()
                WHERE EXISTS (SELECT 1 FROM "Residents") OR EXISTS (SELECT 1 FROM "Rooms")
                   OR EXISTS (SELECT 1 FROM "BillingPeriods") OR EXISTS (SELECT 1 FROM "RecurringExpenses")
                   OR EXISTS (SELECT 1 FROM "ImportRules");
                """);

            // From now on every row gets its house from the application, never from a default
            foreach (var table in new[] { "Residents", "Rooms", "BillingPeriods", "RecurringExpenses", "ImportRules" })
                migrationBuilder.Sql($"""ALTER TABLE "{table}" ALTER COLUMN "HouseId" DROP DEFAULT;""");

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HouseMembers",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    HouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HouseMembers", x => new { x.HouseId, x.UserId });
                    table.ForeignKey(
                        name: "FK_HouseMembers_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HouseMembers_Houses_HouseId",
                        column: x => x.HouseId,
                        principalTable: "Houses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_HouseId",
                table: "Rooms",
                column: "HouseId");

            migrationBuilder.CreateIndex(
                name: "IX_Residents_HouseId",
                table: "Residents",
                column: "HouseId");

            migrationBuilder.CreateIndex(
                name: "IX_RecurringExpenses_HouseId",
                table: "RecurringExpenses",
                column: "HouseId");

            migrationBuilder.CreateIndex(
                name: "IX_ImportRules_HouseId",
                table: "ImportRules",
                column: "HouseId");

            migrationBuilder.CreateIndex(
                name: "IX_ImportRules_HouseId_Pattern",
                table: "ImportRules",
                columns: new[] { "HouseId", "Pattern" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPeriods_HouseId",
                table: "BillingPeriods",
                column: "HouseId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingPeriods_HouseId_ReferenceMonth",
                table: "BillingPeriods",
                columns: new[] { "HouseId", "ReferenceMonth" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HouseMembers_UserId",
                table: "HouseMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Houses_Slug",
                table: "Houses",
                column: "Slug",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BillingPeriods_Houses_HouseId",
                table: "BillingPeriods",
                column: "HouseId",
                principalTable: "Houses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ImportRules_Houses_HouseId",
                table: "ImportRules",
                column: "HouseId",
                principalTable: "Houses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RecurringExpenses_Houses_HouseId",
                table: "RecurringExpenses",
                column: "HouseId",
                principalTable: "Houses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Residents_Houses_HouseId",
                table: "Residents",
                column: "HouseId",
                principalTable: "Houses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Rooms_Houses_HouseId",
                table: "Rooms",
                column: "HouseId",
                principalTable: "Houses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BillingPeriods_Houses_HouseId",
                table: "BillingPeriods");

            migrationBuilder.DropForeignKey(
                name: "FK_ImportRules_Houses_HouseId",
                table: "ImportRules");

            migrationBuilder.DropForeignKey(
                name: "FK_RecurringExpenses_Houses_HouseId",
                table: "RecurringExpenses");

            migrationBuilder.DropForeignKey(
                name: "FK_Residents_Houses_HouseId",
                table: "Residents");

            migrationBuilder.DropForeignKey(
                name: "FK_Rooms_Houses_HouseId",
                table: "Rooms");

            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            migrationBuilder.DropTable(
                name: "HouseMembers");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.DropTable(
                name: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "Houses");

            migrationBuilder.DropIndex(
                name: "IX_Rooms_HouseId",
                table: "Rooms");

            migrationBuilder.DropIndex(
                name: "IX_Residents_HouseId",
                table: "Residents");

            migrationBuilder.DropIndex(
                name: "IX_RecurringExpenses_HouseId",
                table: "RecurringExpenses");

            migrationBuilder.DropIndex(
                name: "IX_ImportRules_HouseId",
                table: "ImportRules");

            migrationBuilder.DropIndex(
                name: "IX_ImportRules_HouseId_Pattern",
                table: "ImportRules");

            migrationBuilder.DropIndex(
                name: "IX_BillingPeriods_HouseId",
                table: "BillingPeriods");

            migrationBuilder.DropIndex(
                name: "IX_BillingPeriods_HouseId_ReferenceMonth",
                table: "BillingPeriods");

            migrationBuilder.DropColumn(
                name: "HouseId",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "HouseId",
                table: "Residents");

            migrationBuilder.DropColumn(
                name: "HouseId",
                table: "RecurringExpenses");

            migrationBuilder.DropColumn(
                name: "HouseId",
                table: "ImportRules");

            migrationBuilder.DropColumn(
                name: "HouseId",
                table: "BillingPeriods");

            migrationBuilder.CreateIndex(
                name: "IX_ImportRules_Pattern",
                table: "ImportRules",
                column: "Pattern",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BillingPeriods_ReferenceMonth",
                table: "BillingPeriods",
                column: "ReferenceMonth",
                unique: true);
        }
    }
}
