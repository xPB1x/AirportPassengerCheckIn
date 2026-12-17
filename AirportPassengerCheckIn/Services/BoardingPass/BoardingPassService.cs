using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.DTOs;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.BoardingPass.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Services.BoardingPass
{
    public class BoardingPassService : IBoardingPassService
    {
        private readonly ApplicationDbContext _context;
        private readonly TimeProvider _timeProvider;

        public BoardingPassService(ApplicationDbContext context, TimeProvider timeProvider)
        {
            _context = context;
            _timeProvider = timeProvider;
        }

        public async Task<BoardingPassDTO?> GetForPassengerAsync(string userId, int bookingPassengerId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                return null;

            var registrations = _context.Registrations
                .Where(r => r.BookingPassenger.Booking.UserId == userId);

            return await GetBoardingPassAsync(registrations, bookingPassengerId);
        }

        public Task<BoardingPassDTO?> GetForStaffAsync(int bookingPassengerId)
        {
            return GetBoardingPassAsync(_context.Registrations, bookingPassengerId);
        }

        private async Task<BoardingPassDTO?> GetBoardingPassAsync(
            IQueryable<Models.Registration> registrations, int bookingPassengerId)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;

            var data = await registrations
                .AsNoTracking()
                .Where(r => r.BookingPassengerId == bookingPassengerId &&
                            r.Status == RegistrationStatus.Finished &&
                            r.Seat != null &&
                            r.BookingPassenger.Booking.Status == BookingStatus.Confirmed &&
                            r.BookingPassenger.Booking.Flight.DepartureTime > now)
                .Select(r => new
                {
                    r.BookingPassenger.Passenger.LastName,
                    r.BookingPassenger.Passenger.FirstName,
                    r.BookingPassenger.Passenger.MiddleName,
                    r.BookingPassenger.Booking.BookingNumber,
                    r.BookingPassenger.Booking.Flight.FlightNumber,
                    r.BookingPassenger.Booking.Flight.DepartureTime,
                    r.BookingPassenger.Booking.Flight.DepartureAirport.TimeZoneId,
                    DepartureAirport = r.BookingPassenger.Booking.Flight.DepartureAirport.CodeIATA,
                    ArrivalAirport = r.BookingPassenger.Booking.Flight.ArrivalAirport.CodeIATA,
                    DepartureCity = r.BookingPassenger.Booking.Flight.DepartureAirport.City,
                    ArrivalCity = r.BookingPassenger.Booking.Flight.ArrivalAirport.City,
                    r.Seat!.SeatNumber,
                    r.BookingPassenger.SeatClass,
                    r.RegistrationTime,
                    r.Type
                })
                .SingleOrDefaultAsync();

            if (data == null)
                return null;

            var timeZone = TimeZoneInfo.FindSystemTimeZoneById(data.TimeZoneId);

            return new BoardingPassDTO
            {
                PassengerName = $"{data.LastName} {data.FirstName} {data.MiddleName}".Trim(),
                BookingNumber = data.BookingNumber,
                FlightNumber = data.FlightNumber,
                SeatNumber = data.SeatNumber,
                SeatClass = data.SeatClass,
                DepartureAirport = data.DepartureAirport,
                ArrivalAirport = data.ArrivalAirport,
                DepartureCity = data.DepartureCity,
                ArrivalCity = data.ArrivalCity,
                DepartureTime = TimeZoneInfo.ConvertTimeFromUtc(data.DepartureTime, timeZone),
                RegistrationTime = data.RegistrationTime,
                RegistrationType = data.Type
            };
        }
    }
}
