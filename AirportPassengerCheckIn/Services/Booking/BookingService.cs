using AirportPassengerCheckIn.Data;
using Microsoft.EntityFrameworkCore;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.DTOs.Bookings;
using AirportPassengerCheckIn.Models;


namespace AirportPassengerCheckIn.Services.Booking
{
    public class BookingService
    {
        private readonly ApplicationDbContext _context;
        private readonly BookingNumberService _numberGenerator;
        public BookingService(ApplicationDbContext context,
                              BookingNumberService generator)
        {
            _context = context;
            _numberGenerator = generator;
        }

        public async Task<CreateBookingResponse> CreateBookingAsync(
            CreateBookingRequest request,
            string userId)
        {
            if (request.Passengers == null || request.Passengers.Count == 0)
            {
                throw new InvalidOperationException("Empty Booking");
            }

            var passportNumbers = request.Passengers
                .Select(p => p.PassportNumber.Trim())
                .ToList();

            if (passportNumbers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != passportNumbers.Count)
            {
                throw new InvalidOperationException("There shouldnt be identical passports");
            }

            var flight = await _context.Flights
                .Include(f => f.Aircraft)
                    .ThenInclude(a => a.Seats)
                .FirstOrDefaultAsync(f => f.Id == request.FlightId);

            if (flight == null)
            {
                throw new InvalidOperationException("Flight is not found");
            }

            if (flight.DepartureTime < DateTime.UtcNow)
            {
                throw new InvalidOperationException("Flight has already left");
            }

            int totalSeats = flight.Aircraft.Seats.Count;

            int bookingPassengers = await _context.Bookings
                .Where(b => b.FlightId == flight.Id && b.Status != BookingStatus.Cancelled)
                .SelectMany(b => b.BookingPassengers)
                .CountAsync();

            if (bookingPassengers + request.Passengers.Count > totalSeats)
            {
                throw new InvalidOperationException("Not enough available seats");
            }

            var booking = new Models.Booking
            {
                UserId = userId,
                BookingNumber = await _numberGenerator.GenerateAsync(),
                CreatedAt = DateTime.UtcNow,
                Status = BookingStatus.Confirmed,
                FlightId = flight.Id
            };

            foreach (var passengerRequest in request.Passengers)
            {
                string passportNumber = passengerRequest.PassportNumber.Trim();

                var passenger = await _context.Passengers.FirstOrDefaultAsync(p => p.PassportNumber == passportNumber);
                if (passenger == null)
                {
                    passenger = new Passenger
                    {
                        FirstName = passengerRequest.FirstName.Trim(),
                        LastName = passengerRequest.LastName.Trim(),
                        MiddleName = passengerRequest.MiddleName?.Trim(),
                        BirthDate = passengerRequest.BirthDate!.Value,
                        PassportNumber = passportNumber
                    };

                    _context.Passengers.Add(passenger);
                }
                else
                {
                    bool passengerDataMatches =
                        string.Equals(passenger.FirstName, passengerRequest.FirstName.Trim(),
                            StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(passenger.LastName, passengerRequest.LastName.Trim(),
                            StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(passenger.MiddleName ?? "", passengerRequest.MiddleName?.Trim() ?? "",
                            StringComparison.OrdinalIgnoreCase) &&
                        passenger.BirthDate == passengerRequest.BirthDate!.Value;

                    if (!passengerDataMatches)
                    {
                        throw new InvalidOperationException("Passenger's data doesn't match the data in the System");
                    }
                }

                booking.BookingPassengers.Add(new BookingPassenger
                {
                    Passenger = passenger
                });
            }
            _context.Bookings.Add(booking);

            await _context.SaveChangesAsync();

            return new CreateBookingResponse
            {
                Id = booking.Id,
                BookingNumber = booking.BookingNumber,
                CreatedAt = booking.CreatedAt,
                Status = booking.Status.ToString(),
                FlightId = booking.FlightId,
                PassengerCount = booking.BookingPassengers.Count
            };
        }

        public async Task<bool> CancelBookingAsync(
            string bookingNumber,
            string userId,
            bool canManageAll)
        {
            var booking = await _context.Bookings
                .Include(b => b.BookingPassengers)
                    .ThenInclude(bp => bp.Registrations)
                .FirstOrDefaultAsync(b => b.BookingNumber == bookingNumber &&
                    (canManageAll || b.UserId == userId));

            if (booking == null || booking.Status == BookingStatus.Cancelled)
            {
                return false;
            }


            foreach(var bookingPassenger in booking.BookingPassengers)
            {
                var registration = bookingPassenger.Registration;
                if (registration == null || 
                    registration.Status == RegistrationStatus.Canceled)
                {
                    continue;
                }
                if (registration.Status == RegistrationStatus.Finished)
                {
                    return false;
                }

                registration.Status = RegistrationStatus.Canceled;
                registration.CancellationDateTime = DateTime.UtcNow;
            }
            booking.Status = BookingStatus.Cancelled;

            await _context.SaveChangesAsync();

            return true;
        }
    }
}
