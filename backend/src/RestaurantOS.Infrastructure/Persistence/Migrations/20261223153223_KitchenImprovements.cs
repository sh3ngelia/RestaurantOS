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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
