using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261225233831_SpoonWires : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Das Gewürzkarussell hat jetzt einen Löffel mit Waage und eigenem Servo. Unter "Bauen" neu anschließen.
        migrationBuilder.Sql("""
            DELETE FROM kitchen."Wires" WHERE "StationId" IN (SELECT "Id" FROM kitchen."Stations" WHERE "Kind" = 'SpiceRack');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {

    }
}
