using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Inventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProductVariants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductBarcodes_Products_ProductId",
                schema: "inventory",
                table: "ProductBarcodes");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductReceiptAliases_Products_ProductId",
                schema: "inventory",
                table: "ProductReceiptAliases");

            migrationBuilder.RenameColumn(
                name: "ProductId",
                schema: "inventory",
                table: "ProductReceiptAliases",
                newName: "VariantId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductReceiptAliases_ProductId",
                schema: "inventory",
                table: "ProductReceiptAliases",
                newName: "IX_ProductReceiptAliases_VariantId");

            migrationBuilder.RenameColumn(
                name: "ProductId",
                schema: "inventory",
                table: "ProductBarcodes",
                newName: "VariantId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductBarcodes_ProductId",
                schema: "inventory",
                table: "ProductBarcodes",
                newName: "IX_ProductBarcodes_VariantId");

            migrationBuilder.CreateTable(
                name: "ProductVariants",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "case_insensitive"),
                    PackageSize = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Brand = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductVariants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductVariants_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "inventory",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_ProductId_Name",
                schema: "inventory",
                table: "ProductVariants",
                columns: new[] { "ProductId", "Name" },
                unique: true);

            // Bestehende Daten umziehen. Nach dem RenameColumn oben steht in "VariantId" noch die Produkt-Id.
            // Barcodes: eine Variante pro Produkt und Code, mit dessen Packungsgröße und Marke. Name = Code,
            // weil es sonst nichts Eindeutiges gibt. Umbenennen kann man sie danach im UI.
            migrationBuilder.Sql("""
                INSERT INTO inventory."ProductVariants" ("Id", "ProductId", "Name", "PackageSize", "Brand", "CreatedAt")
                SELECT gen_random_uuid(), b."VariantId", b."Code", max(b."PackageSize"), max(b."Brand"), now()
                FROM inventory."ProductBarcodes" b
                GROUP BY b."VariantId", b."Code";

                UPDATE inventory."ProductBarcodes" b SET "VariantId" = v."Id"
                FROM inventory."ProductVariants" v
                WHERE v."ProductId" = b."VariantId" AND v."Name" = b."Code";
                """);

            // Bon-Texte: eine Variante pro Produkt und Text (Name = Text), so wie der Kassenzettel-Dialog sie künftig anlegt.
            migrationBuilder.Sql("""
                INSERT INTO inventory."ProductVariants" ("Id", "ProductId", "Name", "PackageSize", "Brand", "CreatedAt")
                SELECT gen_random_uuid(), a."VariantId", a."Text", NULL, NULL, now()
                FROM inventory."ProductReceiptAliases" a
                GROUP BY a."VariantId", a."Text"
                ON CONFLICT DO NOTHING;

                UPDATE inventory."ProductReceiptAliases" a SET "VariantId" = v."Id"
                FROM inventory."ProductVariants" v
                WHERE v."ProductId" = a."VariantId" AND v."Name" = a."Text";
                """);

            migrationBuilder.DropColumn(
                name: "Brand",
                schema: "inventory",
                table: "ProductBarcodes");

            migrationBuilder.DropColumn(
                name: "PackageSize",
                schema: "inventory",
                table: "ProductBarcodes");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBarcodes_ProductVariants_VariantId",
                schema: "inventory",
                table: "ProductBarcodes",
                column: "VariantId",
                principalSchema: "inventory",
                principalTable: "ProductVariants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductReceiptAliases_ProductVariants_VariantId",
                schema: "inventory",
                table: "ProductReceiptAliases",
                column: "VariantId",
                principalSchema: "inventory",
                principalTable: "ProductVariants",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProductBarcodes_ProductVariants_VariantId",
                schema: "inventory",
                table: "ProductBarcodes");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductReceiptAliases_ProductVariants_VariantId",
                schema: "inventory",
                table: "ProductReceiptAliases");

            migrationBuilder.AddColumn<string>(
                name: "Brand",
                schema: "inventory",
                table: "ProductBarcodes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PackageSize",
                schema: "inventory",
                table: "ProductBarcodes",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: true);

            // Rückweg: Packungsgröße und Marke zurück an den Barcode, in "VariantId" wieder die Produkt-Id.
            // Varianten ohne Barcode oder Bon-Text gehen dabei verloren.
            migrationBuilder.Sql("""
                UPDATE inventory."ProductBarcodes" b
                SET "PackageSize" = v."PackageSize", "Brand" = v."Brand", "VariantId" = v."ProductId"
                FROM inventory."ProductVariants" v
                WHERE v."Id" = b."VariantId";

                UPDATE inventory."ProductReceiptAliases" a SET "VariantId" = v."ProductId"
                FROM inventory."ProductVariants" v
                WHERE v."Id" = a."VariantId";
                """);

            migrationBuilder.DropTable(
                name: "ProductVariants",
                schema: "inventory");

            migrationBuilder.RenameColumn(
                name: "VariantId",
                schema: "inventory",
                table: "ProductReceiptAliases",
                newName: "ProductId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductReceiptAliases_VariantId",
                schema: "inventory",
                table: "ProductReceiptAliases",
                newName: "IX_ProductReceiptAliases_ProductId");

            migrationBuilder.RenameColumn(
                name: "VariantId",
                schema: "inventory",
                table: "ProductBarcodes",
                newName: "ProductId");

            migrationBuilder.RenameIndex(
                name: "IX_ProductBarcodes_VariantId",
                schema: "inventory",
                table: "ProductBarcodes",
                newName: "IX_ProductBarcodes_ProductId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProductBarcodes_Products_ProductId",
                schema: "inventory",
                table: "ProductBarcodes",
                column: "ProductId",
                principalSchema: "inventory",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductReceiptAliases_Products_ProductId",
                schema: "inventory",
                table: "ProductReceiptAliases",
                column: "ProductId",
                principalSchema: "inventory",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
