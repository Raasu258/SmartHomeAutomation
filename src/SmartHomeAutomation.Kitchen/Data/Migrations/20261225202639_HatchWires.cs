using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261225202639_HatchWires : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Schränke haben jetzt eine Klappe mit eigener Leitung. Unter "Bauen" neu anschließen.
        migrationBuilder.Sql("""
            DELETE FROM kitchen."Wires" WHERE "StationId" IN (
                SELECT "Id" FROM kitchen."Stations" WHERE "Kind" IN ('Cupboard', 'Fridge', 'Freezer', 'FridgeFreezer', 'PotStorage'));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {

    }
}
