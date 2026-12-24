using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261224232019_StorageSlots : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Slot",
            schema: "kitchen",
            table: "StoredItems",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        // Was schon in den Schränken liegt, bekommt der Reihe nach ein Fach.
        migrationBuilder.Sql("""
            UPDATE kitchen."StoredItems" i SET "Slot" = n.slot
            FROM (SELECT "StationId", "ProductId", ROW_NUMBER() OVER (PARTITION BY "StationId", "IsFrozen" ORDER BY "ProductId") AS slot
                  FROM kitchen."StoredItems") n
            WHERE i."StationId" = n."StationId" AND i."ProductId" = n."ProductId";
            """);

        // Schränke haben jetzt mehr Leitungen als vorher. Halb angeschlossen gibt es nicht, also neu anschließen.
        migrationBuilder.Sql("""
            DELETE FROM kitchen."Wires" WHERE "StationId" IN
                (SELECT "Id" FROM kitchen."Stations" WHERE "Kind" IN ('Cupboard', 'Fridge', 'Freezer', 'FridgeFreezer'));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Slot",
            schema: "kitchen",
            table: "StoredItems");
    }
}
