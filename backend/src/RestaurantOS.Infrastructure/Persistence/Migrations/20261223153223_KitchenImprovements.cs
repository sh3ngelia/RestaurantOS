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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DefaultCourse",
                table: "MenuCategories");
        }
    }
}
