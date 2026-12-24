using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Inventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProductStockRulesAndDosing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dosing",
                schema: "inventory",
                table: "Products",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAlwaysAvailable",
                schema: "inventory",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "MinimumStock",
                schema: "inventory",
                table: "Products",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: true);

            // Von Hand ergänzt: Der Seed ändert vorhandene Produkte nicht mehr, also bekommen sie die neuen Angaben hier.
            migrationBuilder.Sql("""
                UPDATE inventory."Products" SET "IsAlwaysAvailable" = true WHERE "Origin" = 'Seed' AND "Name" = 'Wasser';

                UPDATE inventory."Products" SET "Dosing" = 'Liquid' WHERE "Origin" = 'Seed'
                    AND "Name" IN ('Wasser', 'Passierte Tomaten', 'Sahne', 'Milch', 'Olivenöl', 'Gemüsebrühe');

                UPDATE inventory."Products" SET "Dosing" = 'Granular' WHERE "Origin" = 'Seed'
                    AND "Name" IN ('Nudeln', 'Reis', 'Haferflocken', 'Salz', 'Käse, gerieben');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Dosing",
                schema: "inventory",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "IsAlwaysAvailable",
                schema: "inventory",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "MinimumStock",
                schema: "inventory",
                table: "Products");
        }
    }
}
