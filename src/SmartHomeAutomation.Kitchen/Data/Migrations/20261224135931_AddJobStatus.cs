using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddJobStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Von Hand geändert: EF schlägt "" vor. Vorhandene Jobs hätten dann einen Status, den es nicht gibt,
            // und ließen sich nicht mehr laden.
            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "kitchen",
                table: "Jobs",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pending");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                schema: "kitchen",
                table: "Jobs");
        }
    }
}
