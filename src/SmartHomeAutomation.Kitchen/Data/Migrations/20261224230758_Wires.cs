using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261224230758_Wires : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Wires",
            schema: "kitchen",
            columns: table => new
            {
                StationId = table.Column<Guid>(type: "uuid", nullable: false),
                Signal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ControllerId = table.Column<Guid>(type: "uuid", nullable: false),
                Pin = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Wires", x => new { x.StationId, x.Signal });
                table.ForeignKey(
                    name: "FK_Wires_Stations_ControllerId",
                    column: x => x.ControllerId,
                    principalSchema: "kitchen",
                    principalTable: "Stations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Wires_Stations_StationId",
                    column: x => x.StationId,
                    principalSchema: "kitchen",
                    principalTable: "Stations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Wires_ControllerId_Pin",
            schema: "kitchen",
            table: "Wires",
            columns: new[] { "ControllerId", "Pin" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Wires",
            schema: "kitchen");
    }
}
