using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartHomeAutomation.Kitchen.Data.Migrations;

/// <inheritdoc />
public partial class _20261224223618_WaterStation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Wasser war bisher ein Dosierer ohne Fassungsvermögen. Dafür gibt es jetzt eine eigene Art.
        migrationBuilder.Sql("""UPDATE kitchen."Stations" SET "Kind" = 'Water' WHERE "Kind" = 'Doser' AND "Capacity" IS NULL;""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""UPDATE kitchen."Stations" SET "Kind" = 'Doser' WHERE "Kind" = 'Water';""");
    }
}
