using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Inventory.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProductStorageLocationAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:public.case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "inventory",
                table: "Stores",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                collation: "case_insensitive",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "inventory",
                table: "StorageLocations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                collation: "case_insensitive",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "inventory",
                table: "Products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                collation: "case_insensitive",
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<Guid>(
                name: "DefaultStorageLocationId",
                schema: "inventory",
                table: "Products",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Settings",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    StorageEnabled = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "inventory",
                table: "Settings",
                columns: new[] { "Id", "StorageEnabled" },
                values: new object[] { 1, true });

            migrationBuilder.CreateIndex(
                name: "IX_Products_DefaultStorageLocationId",
                schema: "inventory",
                table: "Products",
                column: "DefaultStorageLocationId");

            migrationBuilder.AddForeignKey(
                name: "FK_Products_StorageLocations_DefaultStorageLocationId",
                schema: "inventory",
                table: "Products",
                column: "DefaultStorageLocationId",
                principalSchema: "inventory",
                principalTable: "StorageLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Products_StorageLocations_DefaultStorageLocationId",
                schema: "inventory",
                table: "Products");

            migrationBuilder.DropTable(
                name: "Settings",
                schema: "inventory");

            migrationBuilder.DropIndex(
                name: "IX_Products_DefaultStorageLocationId",
                schema: "inventory",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DefaultStorageLocationId",
                schema: "inventory",
                table: "Products");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:CollationDefinition:public.case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "inventory",
                table: "Stores",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldCollation: "case_insensitive");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "inventory",
                table: "StorageLocations",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldCollation: "case_insensitive");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "inventory",
                table: "Products",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldCollation: "case_insensitive");
        }
    }
}
