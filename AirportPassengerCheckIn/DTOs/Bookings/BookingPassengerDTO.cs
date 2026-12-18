namespace AirportPassengerCheckIn.DTOs.Bookings
{
    public class BookingPassengerDTO
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? MiddleName { get; set; }
        public string PassportNumber { get; set; } = string.Empty;
        public string SeatClass { get; set; } = string.Empty;
        public int CountPaidBaggages { get; set; }

        public string? RegistrationStatus { get; set; }
        public string? SeatNumber { get; set; }
    }
}
