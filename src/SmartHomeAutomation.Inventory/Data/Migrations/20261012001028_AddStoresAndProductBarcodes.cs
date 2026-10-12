using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Inventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStoresAndProductBarcodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Stores",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stores", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductBarcodes",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    StoreId = table.Column<Guid>(type: "uuid", nullable: true),
                    PackageSize = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Brand = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductBarcodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductBarcodes_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "inventory",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductBarcodes_Stores_StoreId",
                        column: x => x.StoreId,
                        principalSchema: "inventory",
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_Code_StoreId",
                schema: "inventory",
                table: "ProductBarcodes",
                columns: new[] { "Code", "StoreId" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_ProductId",
                schema: "inventory",
                table: "ProductBarcodes",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_StoreId",
                schema: "inventory",
                table: "ProductBarcodes",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Stores_Name",
                schema: "inventory",
                table: "Stores",
                column: "Name",
                unique: true);

            // Handgeschrieben: Vorhandene Barcodes als GTIN übernehmen, BEVOR die alte Spalte verschwindet.
            // EF hätte die Spalte sonst einfach gelöscht. 12 Ziffern → führende 0 wie in Gtin.Normalize,
            // sonst findet der Lookup sie nicht. Prüfziffer usw. wird hier nicht geprüft.
            migrationBuilder.Sql("""
                INSERT INTO inventory."ProductBarcodes" ("Id", "ProductId", "Code")
                SELECT gen_random_uuid(), "Id",
                       CASE WHEN "Barcode" ~ '^[0-9]{12}$' THEN '0' || "Barcode" ELSE "Barcode" END
                FROM inventory."Products"
                WHERE "Barcode" IS NOT NULL;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Products_Barcode",
                schema: "inventory",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Barcode",
                schema: "inventory",
                table: "Products");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                schema: "inventory",
                table: "Products",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            // Rückweg: Das alte Modell kennt nur einen Barcode pro Produkt und keine Läden.
            // Pro Produkt bleibt der älteste GTIN erhalten, Laden-Codes gehen verloren.
            migrationBuilder.Sql("""
                UPDATE inventory."Products" p
                SET "Barcode" = b."Code"
                FROM (
                    SELECT DISTINCT ON ("ProductId") "ProductId", "Code"
                    FROM inventory."ProductBarcodes"
                    WHERE "StoreId" IS NULL
                    ORDER BY "ProductId", "Id"
                ) b
                WHERE p."Id" = b."ProductId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Barcode",
                schema: "inventory",
                table: "Products",
                column: "Barcode",
                unique: true);

            migrationBuilder.DropTable(
                name: "ProductBarcodes",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "Stores",
                schema: "inventory");
        }
    }
}
