using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Payments");

            migrationBuilder.AlterColumn<Guid>(
                name: "ReceivedByUserId",
                table: "Payments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AmountTendered",
                table: "Payments",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Tip",
                table: "Payments",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentId",
                table: "OrderItems",
                type: "uuid",
                nullable: true);

            // Existing order items and categories get the reduced rate (7%).
            migrationBuilder.AddColumn<decimal>(
                name: "VatPercent",
                table: "OrderItems",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 7m);

            migrationBuilder.AddColumn<int>(
                name: "VatRate",
                table: "OrderItems",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "VatRate",
                table: "MenuCategories",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "TipPools",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ServicePercent = table.Column<int>(type: "integer", nullable: false),
                    KitchenPercent = table.Column<int>(type: "integer", nullable: false),
                    BarPercent = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipPools", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "TipPools",
                columns: new[] { "Id", "BarPercent", "CreatedAt", "DeletedAt", "IsDeleted", "KitchenPercent", "ServicePercent", "UpdatedAt" },
                values: new object[] { new Guid("0f6d3c2a-8b1e-4f57-9a4c-5e2d7b9f1c30"), 10, new DateTime(2026, 12, 20, 0, 0, 0, 0, DateTimeKind.Utc), null, false, 30, 60, null });

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_PaymentId",
                table: "OrderItems",
                column: "PaymentId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_Payments_PaymentId",
                table: "OrderItems",
                column: "PaymentId",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_Payments_PaymentId",
                table: "OrderItems");

            migrationBuilder.DropTable(
                name: "TipPools");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_PaymentId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "AmountTendered",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Tip",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "PaymentId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "VatPercent",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "VatRate",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "VatRate",
                table: "MenuCategories");

            migrationBuilder.AlterColumn<Guid>(
                name: "ReceivedByUserId",
                table: "Payments",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Payments",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }
    }
}
