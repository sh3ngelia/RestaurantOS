using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KitchenImprovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RoundNumber",
                table: "OrderItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SentAt",
                table: "OrderItems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DefaultCourse",
                table: "MenuCategories",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.CreateTable(
                name: "TipDistributions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Total = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    SavedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SavedByName = table.Column<string>(type: "character varying(201)", maxLength: 201, nullable: false),
                    SavedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipDistributions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipDistributions_Users_SavedByUserId",
                        column: x => x.SavedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TipDistributionLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TipDistributionId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FullName = table.Column<string>(type: "character varying(201)", maxLength: 201, nullable: false),
                    Group = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    EditedByHand = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipDistributionLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipDistributionLines_TipDistributions_TipDistributionId",
                        column: x => x.TipDistributionId,
                        principalTable: "TipDistributions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TipDistributionLines_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TipDistributionLines_TipDistributionId",
                table: "TipDistributionLines",
                column: "TipDistributionId");

            migrationBuilder.CreateIndex(
                name: "IX_TipDistributionLines_UserId",
                table: "TipDistributionLines",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TipDistributions_Date",
                table: "TipDistributions",
                column: "Date",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_TipDistributions_SavedByUserId",
                table: "TipDistributions",
                column: "SavedByUserId");

            // The course the order screen picked from the category name until now.
            migrationBuilder.Sql("""
                UPDATE "MenuCategories" SET "DefaultCourse" = 3 WHERE "Name" ILIKE '%dessert%';
                UPDATE "MenuCategories" SET "DefaultCourse" = 1 WHERE "Name" ILIKE '%starter%';
                """);

            // Rounds were not recorded before, so everything already sent counts as round 1. Status 6 is Draft.
            migrationBuilder.Sql("""
                UPDATE "OrderItems" i
                SET "RoundNumber" = 1,
                    "SentAt" = COALESCE((SELECT MIN(f."FiredAt") FROM "OrderItems" f WHERE f."OrderId" = i."OrderId"), i."CreatedAt")
                WHERE i."Status" <> 6;
                """);

            // Cancelled and voided orders keep the table and waiter they show today. Status 7 is Cancelled.
            migrationBuilder.Sql("""
                UPDATE "Orders" o SET "ClosedTableNumber" = t."TableNumber"
                FROM "Tables" t WHERE o."TableId" = t."Id" AND o."Status" = 7;

                UPDATE "Orders" o SET "ClosedWaiterName" = u."FirstName" || ' ' || u."LastName"
                FROM "Users" u WHERE o."WaiterId" = u."Id" AND o."Status" = 7;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TipDistributionLines");

            migrationBuilder.DropTable(
                name: "TipDistributions");

            migrationBuilder.DropColumn(
                name: "RoundNumber",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "SentAt",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "DefaultCourse",
                table: "MenuCategories");
        }
    }
}
