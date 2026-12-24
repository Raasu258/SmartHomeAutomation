using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261224225646_BeltDrive : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "Drive_MaxSpeed",
            schema: "kitchen",
            table: "Stations",
            type: "double precision",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "Drive_Torque",
            schema: "kitchen",
            table: "Stations",
            type: "double precision",
            nullable: true);

        // Bänder, die schon stehen, bekommen den Standardmotor (BeltDrive.Default).
        migrationBuilder.Sql("""
            UPDATE kitchen."Stations" SET "Drive_Torque" = 1, "Drive_MaxSpeed" = 0.2 WHERE "Kind" = 'Transporter';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Drive_MaxSpeed",
            schema: "kitchen",
            table: "Stations");

        migrationBuilder.DropColumn(
            name: "Drive_Torque",
            schema: "kitchen",
            table: "Stations");
    }
}
