using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261225194522_ContainerIsOut : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsOut",
            schema: "kitchen",
            table: "StoredItems",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsOut",
            schema: "kitchen",
            table: "StoredItems");
    }
}
