using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingSaaS.Migrations
{
    public partial class AddPricePerNightToRoom : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PricePerHour",
                table: "Rooms",
                newName: "PricePerNight");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PricePerNight",
                table: "Rooms",
                newName: "PricePerHour");
        }
    }
}
