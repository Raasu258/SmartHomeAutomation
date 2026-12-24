using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMachineReadableSteps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                schema: "kitchen",
                table: "CookingSteps",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                // Von Hand geändert: EF schlägt "" vor, das ist kein gültiger CookingStepKind und ließe sich nicht laden.
                defaultValue: "Manual");

            migrationBuilder.AddColumn<int>(
                name: "TargetTemperature",
                schema: "kitchen",
                table: "CookingSteps",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Kind",
                schema: "kitchen",
                table: "CookingSteps");

            migrationBuilder.DropColumn(
                name: "TargetTemperature",
                schema: "kitchen",
                table: "CookingSteps");
        }
    }
}
