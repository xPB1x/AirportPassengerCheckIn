using AirportKeysGenerator;
using AirportPassengerCheckIn.Data;

namespace AirportPassengerCheckIn.Services.Booking
{
    public class BookingNumberService
    {
        private readonly ApplicationDbContext _context;
        private readonly BookingNumberGenerator _generator;

        public BookingNumberService(ApplicationDbContext context)
        {
            _context = context;
            _generator = new BookingNumberGenerator();
        }

        public async Task<string> GenerateAsync()
        {
            while (true)
            {
                string number = _generator.Generate();
                bool exists = _context.Bookings.Any(b => b.BookingNumber == number);

                if (!exists)
                {
                    return number;
                }
            }
        }
    }
}
