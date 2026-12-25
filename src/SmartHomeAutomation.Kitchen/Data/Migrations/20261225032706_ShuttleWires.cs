using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261225032706_ShuttleWires : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Schränke haben jetzt andere Leitungen, manche alten gibt es nicht mehr. Ohne läuft das Gerät mit eigener Steuerung
        // weiter und lässt sich unter "Bauen" neu anschließen.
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
