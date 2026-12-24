using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261224225348_FridgeFreezer : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsFrozen",
            schema: "kitchen",
            table: "StoredItems",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        // Was schon in einem Gefrierschrank liegt, ist gefroren.
        migrationBuilder.Sql("""
            UPDATE kitchen."StoredItems" SET "IsFrozen" = TRUE
            WHERE "StationId" IN (SELECT "Id" FROM kitchen."Stations" WHERE "Kind" = 'Freezer');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsFrozen",
            schema: "kitchen",
            table: "StoredItems");
    }
}
