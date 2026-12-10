using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AirportManagement.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RealAirlines : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Airline",
                table: "Aircrafts",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "TK");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Airline",
                table: "Aircrafts");
        }
    }
}
