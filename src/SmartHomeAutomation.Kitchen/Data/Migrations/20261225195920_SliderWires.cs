using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261225195920_SliderWires : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Band und Spülmaschine haben mehr Leitungen als früher, halb angeschlossen gibt es nicht. Unter "Bauen" neu anschließen.
        migrationBuilder.Sql("""
            DELETE FROM kitchen."Wires" WHERE "StationId" IN (
                SELECT "Id" FROM kitchen."Stations" WHERE "Kind" IN ('Transporter', 'Dishwasher'));
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {

    }
}
