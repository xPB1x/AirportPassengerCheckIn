using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.Models;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Models.Identity;

namespace AirportPassengerCheckIn.Test.Infrastructure
{
    public static class TestDataFactory
    {
        public static async Task<BookingPassenger> CreateBookingPassengerAsync(
            ApplicationDbContext context,
            DateTime departureTime,
            string userId = "test-user")
        {
            var user = new ApplicationUser
            {
                Id = userId,
                UserName = userId,
                NormalizedUserName = userId.ToUpperInvariant(),
                Email = $"{userId}@test.com",
            };

            var departureAirport = new Airport
            {
                Name = "Airport 1",
                CodeIATA = "AAA",
                Country = "Test Country",
                City = "City 1",
                TimeZoneId = "UTC"
            };

            var arrivalAirport = new Airport
            {
                Name = "Airport 2",
                CodeIATA = "BBB",
                Country = "Test Country",
                City = "City 2",
                TimeZoneId = "UTC"
            };

            var aircraftType = new AircraftType
            {
                Company = "Test Company",
                Model = "Test Model",
                NumberOfSeats = 100
            };

            var aircraft = new Aircraft
            {
                AircraftNumber = "TEST-001",
                AircraftType = aircraftType
            };

            var flight = new Flight
            {
                FlightNumber = "TEST-100",
                DepartureTime = departureTime,
                ArrivalTime = departureTime.AddHours(3),
                DepartureAirport = departureAirport,
                ArrivalAirport = arrivalAirport,
                Aircraft = aircraft,
                MaxBaggageWeight = 23
            };

            var passenger = new Passenger
            {
                FirstName = "Ivan",
                LastName = "Smirnov",
                MiddleName = "Alekseevich",
                BirthDate = new DateOnly(2006, 8, 17),
                PassportNumber = "TEST123456"
            };

            var booking = new Booking
            {
                User = user,
                BookingNumber = "TESTBOOKING001",
                CreatedAt = DateTime.UtcNow,
                Status = BookingStatus.Confirmed,
                Flight = flight
            };


            var bookingPassenger = new BookingPassenger
            {
                Booking = booking,
                Passenger = passenger,
                SeatClass = SeatClass.Economy
            };

            context.BookingPassengers.Add(bookingPassenger);

            await context.SaveChangesAsync();

            return bookingPassenger;
        }

        public static async Task<Seat> CreateSeatAsync(ApplicationDbContext context,
            Aircraft aircraft, string number, SeatClass seatClass = SeatClass.Economy)
        {
            var seat = new Seat { Aircraft = aircraft, SeatNumber = number, Class = seatClass };
            context.Seats.Add(seat);
            await context.SaveChangesAsync();
            return seat;
        }

        public static async Task<Registration> CreateRegistrationAsync(
            ApplicationDbContext context, BookingPassenger passenger, DateTime time,
            Seat? seat = null, RegistrationStatus status = RegistrationStatus.Active,
            RegistrationType type = RegistrationType.Online)
        {
            var registration = new Registration
            {
                BookingPassenger = passenger,
                RegistrationTime = time,
                Type = type,
                Status = status,
                Seat = seat,
                CancellationDateTime = status == RegistrationStatus.Canceled ? time : null,
                AirportEmployee = type == RegistrationType.Airport
                    ? await CreateEmployeeAsync(context) : null
            };
            context.Registrations.Add(registration);
            await context.SaveChangesAsync();
            return registration;
        }

        public static async Task<BookingPassenger> CreateAdditionalPassengerAsync(
            ApplicationDbContext context, Booking booking, string passport = "TEST654321")
        {
            var passenger = new BookingPassenger
            {
                Booking = booking,
                SeatClass = SeatClass.Economy,
                Passenger = new Passenger
                {
                    FirstName = "Anna",
                    LastName = "Petrova",
                    BirthDate = new DateOnly(2000, 5, 1),
                    PassportNumber = passport
                }
            };
            context.BookingPassengers.Add(passenger);
            await context.SaveChangesAsync();
            return passenger;
        }

        public static async Task<Aircraft> CreateAircraftAsync(ApplicationDbContext context,
            AircraftType type, string number)
        {
            var aircraft = new Aircraft { AircraftType = type, AircraftNumber = number };
            context.Aircrafts.Add(aircraft);
            await context.SaveChangesAsync();
            return aircraft;
        }

        public static async Task<Flight> CreateFlightAsync(ApplicationDbContext context,
            Flight original, string number, DateTime departure)
        {
            var flight = new Flight
            {
                FlightNumber = number,
                DepartureTime = departure,
                ArrivalTime = departure.AddHours(3),
                DepartureAirportId = original.DepartureAirportId,
                ArrivalAirportId = original.ArrivalAirportId,
                AircraftId = original.AircraftId,
                MaxBaggageWeight = original.MaxBaggageWeight
            };
            context.Flights.Add(flight);
            await context.SaveChangesAsync();
            return flight;
        }

        public static async Task<AirportEmployee> CreateEmployeeAsync(ApplicationDbContext context)
        {
            var employee = new AirportEmployee
            {
                FirstName = "Alex",
                LastName = "Ivanov",
                Position = "Check-in agent"
            };
            context.AirportEmployees.Add(employee);
            await context.SaveChangesAsync();
            return employee;
        }
    }
}
