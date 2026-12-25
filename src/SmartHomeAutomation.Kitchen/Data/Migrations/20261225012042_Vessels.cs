using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261225012042_Vessels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Vessels",
            schema: "kitchen",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                StationId = table.Column<Guid>(type: "uuid", nullable: false),
                Slot = table.Column<int>(type: "integer", nullable: true),
                Soil = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Contents = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                UsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Vessels", x => x.Id);
                table.ForeignKey(
                    name: "FK_Vessels_Stations_StationId",
                    column: x => x.StationId,
                    principalSchema: "kitchen",
                    principalTable: "Stations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Vessels_Kind_Number",
            schema: "kitchen",
            table: "Vessels",
            columns: new[] { "Kind", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vessels_StationId",
            schema: "kitchen",
            table: "Vessels",
            column: "StationId");

        // Schränke, die es schon gibt, bekommen drei Dosen in ihre ersten freien Fächer. Sonst könnten sie nichts mehr herausgeben.
        // Bei der Kombi stehen Dosen im Kühlteil, deshalb zählt Gefrorenes nur beim Gefrierschrank mit.
        migrationBuilder.Sql("""
            INSERT INTO kitchen."Vessels" ("Id", "Kind", "Number", "StationId", "Slot", "Soil", "Contents")
            SELECT gen_random_uuid(), 'Box', ROW_NUMBER() OVER (ORDER BY s."Name", s."Id", free.slot), s."Id", free.slot, 'Clean', '{}'
            FROM kitchen."Stations" s
            CROSS JOIN LATERAL (
                SELECT slot FROM generate_series(1, 1000) AS slot
                WHERE NOT EXISTS (SELECT 1 FROM kitchen."StoredItems" i
                                  WHERE i."StationId" = s."Id" AND i."Slot" = slot AND i."IsFrozen" = (s."Kind" = 'Freezer'))
                ORDER BY slot LIMIT 3) free
            WHERE s."Kind" IN ('Cupboard', 'Fridge', 'Freezer', 'FridgeFreezer');
            """);

        // Topfschränke waren immer voll. Wie viele hineinpassen: dieselbe Rechnung wie Carousel.PlacesIn.
        migrationBuilder.Sql("""
            INSERT INTO kitchen."Vessels" ("Id", "Kind", "Number", "StationId", "Slot", "Soil", "Contents")
            SELECT gen_random_uuid(), 'Pot', ROW_NUMBER() OVER (ORDER BY s."Name", s."Id", place), s."Id", place, 'Clean', '{}'
            FROM kitchen."Stations" s
            CROSS JOIN LATERAL generate_series(1, GREATEST(2,
                FLOOR(2 * (GREATEST(0, s."Placement_Width" - 0.3) + GREATEST(0, s."Placement_Height" - 0.3)) / 0.33))::int) AS place
            WHERE s."Kind" = 'PotStorage';
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Vessels",
            schema: "kitchen");
    }
}
