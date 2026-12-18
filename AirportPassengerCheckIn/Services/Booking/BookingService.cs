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

            foreach (var passenger in request.Passengers)
            {
                if (passenger?.SeatClass == null || !Enum.IsDefined(passenger.SeatClass.Value))
                    throw new InvalidOperationException("Укажите допустимый класс обслуживания.");

                if (passenger.CountPaidBaggages < 0)
                    throw new InvalidOperationException("Количество мест багажа не может быть отрицательным.");
            }

            var passportNumbers = request.Passengers
                .Select(p => p.PassportNumber.Trim())
                .ToList();

            if (passportNumbers.Distinct(StringComparer.OrdinalIgnoreCase).Count() != passportNumbers.Count)
            {
                throw new InvalidOperationException("There shouldnt be identical passports");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            if (_context.Database.IsNpgsql())
            {
                // Одновременные бронирования на один рейс проверяют остаток мест по очереди.
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT \"Id\" FROM \"Flights\" WHERE \"Id\" = {request.FlightId} FOR UPDATE");
            }

            var flight = await _context.Flights
                .Include(f => f.Aircraft)
                    .ThenInclude(a => a.Seats)
                .FirstOrDefaultAsync(f => f.Id == request.FlightId);

            if (flight == null)
            {
                throw new InvalidOperationException("Flight is not found");
            }

            if (flight.DepartureTime <= DateTime.UtcNow)
            {
                throw new InvalidOperationException("Flight has already left");
            }

            var bookedSeats = await _context.BookingPassengers
                .Where(bp => bp.Booking.FlightId == flight.Id &&
                             bp.Booking.Status == BookingStatus.Confirmed)
                .GroupBy(bp => bp.SeatClass)
                .Select(group => new { SeatClass = group.Key, Count = group.Count() })
                .ToDictionaryAsync(item => item.SeatClass, item => item.Count);

            foreach (var group in request.Passengers.GroupBy(p => p.SeatClass!.Value))
            {
                var capacity = flight.Aircraft.Seats.Count(seat => seat.Class == group.Key);
                var available = capacity - bookedSeats.GetValueOrDefault(group.Key);
                if (group.Count() > available)
                    throw new InvalidOperationException($"Недостаточно мест в классе {group.Key}.");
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
                    Passenger = passenger,
                    SeatClass = passengerRequest.SeatClass!.Value,
                    CountPaidBaggages = passengerRequest.CountPaidBaggages
                });
            }
            _context.Bookings.Add(booking);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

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
