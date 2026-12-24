using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261224223946_StorageContents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StoredItems",
            schema: "kitchen",
            columns: table => new
            {
                StationId = table.Column<Guid>(type: "uuid", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StoredItems", x => new { x.StationId, x.ProductId });
                table.ForeignKey(
                    name: "FK_StoredItems_Stations_StationId",
                    column: x => x.StationId,
                    principalSchema: "kitchen",
                    principalTable: "Stations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_StoredItems_ProductId",
            schema: "kitchen",
            table: "StoredItems",
            column: "ProductId");

        // Schränke waren bisher nur Möbel. Jetzt sind sie Geräte, und bis es ein echtes gibt, spielt sie der Simulator.
        migrationBuilder.Sql("""UPDATE kitchen."Stations" SET "IsSimulated" = TRUE WHERE "Kind" IN ('Cupboard', 'Fridge');""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "StoredItems",
            schema: "kitchen");
    }
}
