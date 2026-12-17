using AirportPassengerCheckIn.Models.Enums;

namespace AirportPassengerCheckIn.DTOs
{
    public class BoardingPassDTO
    {
        public string PassengerName { get; set; } = string.Empty;
        public string BookingNumber { get; set; } = string.Empty;
        public string FlightNumber { get; set; } = string.Empty;
        public string SeatNumber { get; set; } = string.Empty;
        public string DepartureAirport { get; set; } = string.Empty;
        public string ArrivalAirport { get; set; } = string.Empty;
        public string DepartureCity { get; set; } = string.Empty;
        public string ArrivalCity { get; set; } = string.Empty;
        public SeatClass SeatClass { get; set; }
        public RegistrationType RegistrationType { get; set; }
        public DateTime DepartureTime { get; set; }
        public DateTime RegistrationTime { get; set; }
    }
}
