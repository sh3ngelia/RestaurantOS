using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClosedOrderSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReceivedByName",
                table: "Payments",
                type: "character varying(201)",
                maxLength: 201,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClosedTableNumber",
                table: "Orders",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClosedWaiterName",
                table: "Orders",
                type: "character varying(201)",
                maxLength: 201,
                nullable: true);

            // Orders closed before this migration keep the table and names they show today. Status 6 is Closed.
            migrationBuilder.Sql("""
                UPDATE "Orders" o SET "ClosedTableNumber" = t."TableNumber"
                FROM "Tables" t WHERE o."TableId" = t."Id" AND o."Status" = 6;

                UPDATE "Orders" o SET "ClosedWaiterName" = u."FirstName" || ' ' || u."LastName"
                FROM "Users" u WHERE o."WaiterId" = u."Id" AND o."Status" = 6;

                UPDATE "Payments" p SET "ReceivedByName" = u."FirstName" || ' ' || u."LastName"
                FROM "Orders" o, "Users" u
                WHERE p."OrderId" = o."Id" AND p."ReceivedByUserId" = u."Id" AND o."Status" = 6;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReceivedByName",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ClosedTableNumber",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ClosedWaiterName",
                table: "Orders");
        }
    }
}
