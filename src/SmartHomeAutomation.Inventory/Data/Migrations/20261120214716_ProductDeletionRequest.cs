using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Inventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProductDeletionRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockEntries_Products_ProductId",
                schema: "inventory",
                table: "StockEntries");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletionRequestedAt",
                schema: "inventory",
                table: "Products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockEntries_Products_ProductId",
                schema: "inventory",
                table: "StockEntries",
                column: "ProductId",
                principalSchema: "inventory",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockEntries_Products_ProductId",
                schema: "inventory",
                table: "StockEntries");

            migrationBuilder.DropColumn(
                name: "DeletionRequestedAt",
                schema: "inventory",
                table: "Products");

            migrationBuilder.AddForeignKey(
                name: "FK_StockEntries_Products_ProductId",
                schema: "inventory",
                table: "StockEntries",
                column: "ProductId",
                principalSchema: "inventory",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
