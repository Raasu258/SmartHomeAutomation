using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMachineRecipes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Revision",
                schema: "kitchen",
                table: "Recipes",
                type: "integer",
                nullable: false,
                // Von Hand geändert (EF schlägt 0 vor): Eine neue Recipe beginnt auch mit 1.
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "MachineRecipes",
                schema: "kitchen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipeRevision = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MachineRecipes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MachineRecipes_Recipes_RecipeId",
                        column: x => x.RecipeId,
                        principalSchema: "kitchen",
                        principalTable: "Recipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MachineSteps",
                schema: "kitchen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MachineRecipeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RecipeStep = table.Column<int>(type: "integer", nullable: true),
                    Instruction = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    TargetTemperature = table.Column<int>(type: "integer", nullable: true),
                    Seconds = table.Column<int>(type: "integer", nullable: false),
                    Power = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MachineSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MachineSteps_MachineRecipes_MachineRecipeId",
                        column: x => x.MachineRecipeId,
                        principalSchema: "kitchen",
                        principalTable: "MachineRecipes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MachineRecipes_RecipeId",
                schema: "kitchen",
                table: "MachineRecipes",
                column: "RecipeId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MachineSteps_MachineRecipeId",
                schema: "kitchen",
                table: "MachineSteps",
                column: "MachineRecipeId");

            // Von Hand ergänzt: Was bisher in den Rezeptschritten stand, zieht ins Maschinenrezept um. Erst danach dürfen die
            // alten Spalten weg. Rezepte, in denen nur Handarbeit stand, bekommen keins (dafür gibt es den Vorschlag).
            migrationBuilder.Sql("""
                INSERT INTO kitchen."MachineRecipes" ("Id", "RecipeId", "RecipeRevision", "UpdatedAt")
                SELECT gen_random_uuid(), r."Id", 1, now()
                FROM kitchen."Recipes" r
                WHERE EXISTS (SELECT 1 FROM kitchen."CookingSteps" s
                              WHERE s."RecipeId" = r."Id" AND s."Kind" NOT IN ('Manual', 'Transport'));

                -- Ein alter Schritt wird zu mehreren neuen: jede Zutat ein eigener (Part 0), dann die Handlung selbst (Part 1).
                WITH parts AS (
                    SELECT s."RecipeId", s."Order" AS "Step", 0 AS "Part", i."ProductId", u."Amount", i."Unit",
                           CASE WHEN i."Unit" = 'Pinch' THEN 'Manual' ELSE 'Dose' END AS "Kind",
                           NULL AS "Instruction", NULL::integer AS "Temperature", 0 AS "Seconds"
                    FROM kitchen."CookingSteps" s
                    JOIN kitchen."StepIngredients" u ON u."CookingStepId" = s."Id"
                    JOIN kitchen."Ingredients" i ON i."Id" = u."IngredientId"
                    UNION ALL
                    SELECT s."RecipeId", s."Order", 1, NULL, NULL, NULL, k."Kind",
                           CASE WHEN k."Kind" = 'Manual' THEN left(concat_ws(': ', s."Name", s."Description"), 500) END,
                           CASE WHEN k."Kind" = 'Heat' THEN s."TargetTemperature" END,
                           CASE WHEN k."Kind" = 'Manual' THEN 0 ELSE t."Seconds" END
                    FROM kitchen."CookingSteps" s
                    CROSS JOIN LATERAL (SELECT least(extract(epoch FROM s."Duration"), 86400)::integer AS "Seconds") t
                    -- Unvollständiges nimmt MachineStep nicht an, also bleibt es Handarbeit.
                    CROSS JOIN LATERAL (SELECT CASE
                        WHEN s."Kind" = 'Heat' AND s."TargetTemperature" IS NULL THEN 'Manual'
                        WHEN s."Kind" IN ('Mix', 'Wait') AND t."Seconds" = 0 THEN 'Manual'
                        ELSE s."Kind" END AS "Kind") k
                    WHERE s."Kind" NOT IN ('Dose', 'Transport')
                )
                INSERT INTO kitchen."MachineSteps"
                    ("Id", "MachineRecipeId", "Order", "Kind", "RecipeStep", "Instruction", "ProductId", "Amount", "Unit", "TargetTemperature", "Seconds")
                SELECT gen_random_uuid(), m."Id",
                       row_number() OVER (PARTITION BY m."Id" ORDER BY p."Step", p."Part", p."ProductId"),
                       p."Kind", p."Step", p."Instruction", p."ProductId", p."Amount", p."Unit", p."Temperature", p."Seconds"
                FROM parts p
                JOIN kitchen."MachineRecipes" m ON m."RecipeId" = p."RecipeId";
                """);

            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "kitchen",
                table: "CookingSteps");

            migrationBuilder.DropColumn(
                name: "TargetTemperature",
                schema: "kitchen",
                table: "CookingSteps");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MachineSteps",
                schema: "kitchen");

            migrationBuilder.DropTable(
                name: "MachineRecipes",
                schema: "kitchen");

            migrationBuilder.DropColumn(
                name: "Revision",
                schema: "kitchen",
                table: "Recipes");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "kitchen",
                table: "CookingSteps",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                // Von Hand geändert: "" wäre keine gültige Art. Die Einzelheiten des Maschinenrezepts gehen beim Zurückdrehen verloren.
                defaultValue: "Manual");

            migrationBuilder.AddColumn<int>(
                name: "TargetTemperature",
                schema: "kitchen",
                table: "CookingSteps",
                type: "integer",
                nullable: true);
        }
    }
}
