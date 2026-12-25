using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261225233759_SampleRecipes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsSample",
            schema: "kitchen",
            table: "Recipes",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        // Schon eingespielte Beispiele, an denen niemand etwas geändert hat: erster Stand, und das Maschinenrezept wurde nach dem Anlegen nicht
        // noch einmal gespeichert. Wann es angelegt wurde, steckt in der Id (UUID v7: die ersten 48 Bit sind Millisekunden seit 1970).
        migrationBuilder.Sql("""
            UPDATE kitchen."Recipes" r SET "IsSample" = true FROM kitchen."MachineRecipes" m
            WHERE m."RecipeId" = r."Id" AND r."Creator" = 'Seed' AND r."Revision" = 1
              AND abs(extract(epoch FROM m."UpdatedAt") * 1000 - ('x' || substr(replace(m."Id"::text, '-', ''), 1, 12))::bit(48)::bigint) < 1000;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsSample",
            schema: "kitchen",
            table: "Recipes");
    }
}
