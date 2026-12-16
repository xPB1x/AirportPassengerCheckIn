using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AirportPassengerCheckIn.Migrations
{
    /// <inheritdoc />
    public partial class RegistrationHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Registrations_BookingPassengerId",
                table: "Registrations");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_BookingPassengerId",
                table: "Registrations",
                column: "BookingPassengerId",
                unique: true,
                filter: "\"Status\" <> 'Canceled'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Registrations_BookingPassengerId",
                table: "Registrations");

            migrationBuilder.CreateIndex(
                name: "IX_Registrations_BookingPassengerId",
                table: "Registrations",
                column: "BookingPassengerId",
                unique: true);
        }
    }
}
