using Microsoft.EntityFrameworkCore;
using AirportPassengerCheckIn.Models;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.DTOs.Bookings;
using AirportPassengerCheckIn.Services.Booking;

namespace AirportPassengerCheckIn.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(ApplicationDbContext context)
        {
            //Block1 Entities without relationships
            if (!await context.Airports.AnyAsync())
            {
                var airports = new List<Airport>
                {
                    new Airport { Name = "Международный аэропорт Шереметьево", CodeIATA = "SVO", Country = "Россия", City = "Москва", TimeZoneId = "Europe/Moscow" },
                    new Airport { Name = "Международный аэропорт Внуково", CodeIATA = "VKO", Country = "Россия", City = "Москва", TimeZoneId = "Europe/Moscow" },
                    new Airport { Name = "Международный аэропорт Сочи", CodeIATA = "AER", Country = "Россия", City = "Сочи", TimeZoneId = "Europe/Moscow" },
                    new Airport { Name= "Аэропорт Пулково", CodeIATA = "LED", Country = "Россия", City = "Санкт-Петербург", TimeZoneId = "Europe/Moscow" },
                };
                await context.Airports.AddRangeAsync(airports);
                await context.SaveChangesAsync();
            }

            if (!await context.AircraftTypes.AnyAsync())
            {
                var aircraftTypes = new List<AircraftType>
                {
                    new AircraftType { Company = "Boeing", Model = "737-800", NumberOfSeats = 189 },
                    new AircraftType { Company = "Boeing", Model = "737 MAX", NumberOfSeats = 220 },
                    new AircraftType { Company = "Boeing", Model = "777-300ER", NumberOfSeats = 316},
                    new AircraftType { Company = "Airbus", Model = "A320-100", NumberOfSeats = 130 },
                    new AircraftType {Company = "Airbus", Model = "A320-200", NumberOfSeats = 150 },
                };
                await context.AircraftTypes.AddRangeAsync(aircraftTypes);
                await context.SaveChangesAsync();
            }

            if (!await context.AirportEmployees.AnyAsync())
            {
                var airportEmployees = new List<AirportEmployee>
                {
                    new AirportEmployee {FirstName="Маргарита", LastName="Татаренко", MiddleName="Евгеньевна",
                        Position="Агент по регистрации"},
                    new AirportEmployee {FirstName="Егор", LastName="Швецов", MiddleName="Михайлович",
                        Position="Агент по регистрации"},
                    new AirportEmployee {FirstName="Дмитрий", LastName="Федин", MiddleName="Алексеевич",
                        Position="Агент по регистрации"}
                };
                await context.AirportEmployees.AddRangeAsync(airportEmployees);
                await context.SaveChangesAsync();
            }

            if (!await context.Aircrafts.AnyAsync())
            {
                var types = await context.AircraftTypes.ToDictionaryAsync(t => new { t.Company, t.Model });
                var aircrafts = new List<Aircraft>
                {
                    new Aircraft { AircraftNumber = "RA-00001", AircraftType = types[new { Company = "Boeing", Model = "737-800" }] },
                    new Aircraft { AircraftNumber = "RA-00002", AircraftType = types[new { Company = "Boeing", Model = "737 MAX" }] },
                    new Aircraft { AircraftNumber = "RA-00003", AircraftType = types[new { Company = "Boeing", Model = "777-300ER" }] },
                    new Aircraft { AircraftNumber = "RA-00004", AircraftType = types[new { Company = "Airbus", Model = "A320-100" }] },
                    new Aircraft { AircraftNumber = "RA-00005", AircraftType = types[new { Company = "Airbus", Model = "A320-200" }] },
                };
                await context.Aircrafts.AddRangeAsync(aircrafts);
                await context.SaveChangesAsync();
            }

            await InitializeFlightsAsync(context);
            await InitializeSeatsAsync(context);
        }

        private static async Task InitializeFlightsAsync(ApplicationDbContext context)
        {
            if (await context.Flights.AnyAsync())
                return;

            var airports = await context.Airports.ToDictionaryAsync(a => a.CodeIATA);
            var aircraft = await context.Aircrafts.ToDictionaryAsync(a => a.AircraftNumber);
            var now = DateTime.UtcNow;

            Flight CreateFlight(string number, string from, string to, string aircraftNumber,
                                int hoursToDeparture, int durationMinutes)
            {
                var departure = now.AddHours(hoursToDeparture);
                return new Flight
                {
                    FlightNumber = number,
                    DepartureAirport = airports[from],
                    ArrivalAirport = airports[to],
                    Aircraft = aircraft[aircraftNumber],
                    DepartureTime = departure,
                    ArrivalTime = departure.AddMinutes(durationMinutes),
                    MaxBaggageWeight = 15m
                };
            }

            context.Flights.AddRange(
                CreateFlight("SU0001", "SVO", "AER", "RA-00001", 3, 235),
                CreateFlight("SU0011", "SVO", "LED", "RA-00002", 5, 110),
                CreateFlight("SU0021", "VKO", "LED", "RA-00003", 12, 230),
                CreateFlight("SU0031", "LED", "AER", "RA-00004", 25, 325),
                CreateFlight("SU0002", "AER", "SVO", "RA-00001", 9, 220),
                CreateFlight("SU0012", "LED", "SVO", "RA-00002", 8, 110),
                CreateFlight("SU0022", "LED", "VKO", "RA-00003", 18, 220),
                CreateFlight("SU0032", "AER", "LED", "RA-00004", 6, 325));
            await context.SaveChangesAsync();
        }

        private static async Task InitializeSeatsAsync(ApplicationDbContext context)
        {
            string[] numbers = ["RA-00001", "RA-00002", "RA-00003", "RA-00004", "RA-00005"];
            var aircraft = await context.Aircrafts.Include(a => a.Seats)
                .Where(a => numbers.Contains(a.AircraftNumber)).ToListAsync();

            foreach (var plane in aircraft)
            {
                var existing = plane.Seats.Select(s => s.SeatNumber).ToHashSet(StringComparer.OrdinalIgnoreCase);
                for (int row = 1; row <= 5; row++)
                {
                    foreach (char letter in row <= 2 ? "ABCD" : "ABCDEF")
                    {
                        string number = $"{row}{letter}";
                        if (!existing.Contains(number))
                            plane.Seats.Add(new Seat
                            {
                                SeatNumber = number,
                                Class = row <= 2 ? SeatClass.Business : SeatClass.Economy
                            });
                    }
                }
            }
            await context.SaveChangesAsync();
        }

        public static async Task InitializeBookingsAsync(ApplicationDbContext context,
            BookingService bookingService, string userId, ILogger logger)
        {
            static CreateBookingPassengerRequest Ticket(string firstName, string lastName, string middleName,
                DateOnly birthDate, string passport, SeatClass seatClass, int bags = 0)
            {
                return new CreateBookingPassengerRequest
                {
                    FirstName = firstName,
                    LastName = lastName,
                    MiddleName = middleName,
                    PassportNumber = passport,
                    BirthDate = birthDate,
                    SeatClass = seatClass,
                    CountPaidBaggages = bags
                };
            }

            var scenarios = new (string Number, List<CreateBookingPassengerRequest> Passengers)[]
            {
                ("SU0032", [
                    Ticket("Павел", "Брызгалов", "Алексеевич", new DateOnly(2006, 8, 17), "1726000000", SeatClass.Business),
                    Ticket("Михаил", "Зякин", "Юрьевич", new DateOnly(2005, 8, 31), "1725000000", SeatClass.Economy)]),
                ("SU0032", [Ticket("Илья", "Горин", "Владимирович", new DateOnly(2004, 7, 28), "1724000000", SeatClass.Economy)]),
                ("SU0001", [Ticket("Никита", "Рогов", "Николаевич", new DateOnly(2004, 1, 26), "1723000000", SeatClass.Business, 2)]),
                ("SU0001", [Ticket("Иван", "Смирнов", "Иванович", new DateOnly(1988, 11, 5), "1715000000", SeatClass.Economy, 1)]),
                ("SU0011", [Ticket("Максим", "Фомин", "Олегович", new DateOnly(1998, 4, 12), "9900181206", SeatClass.Economy)]),
                ("SU0031", [Ticket("Ольга", "Громова", "Андреевна", new DateOnly(1995, 9, 23), "9900181207", SeatClass.Economy)])
            };

            var numbers = scenarios.Select(s => s.Number).Distinct().ToArray();
            var flights = await context.Flights.Where(f => numbers.Contains(f.FlightNumber)).ToListAsync();
            foreach (var scenario in scenarios)
            {
                var matches = flights.Where(f => f.FlightNumber == scenario.Number).ToList();
                if (matches.Count != 1)
                {
                    logger.LogWarning("Для демоброни нужен один рейс {Number}, найдено {Count}.",
                        scenario.Number, matches.Count);
                    continue;
                }

                var flight = matches[0];
                var passports = scenario.Passengers.Select(p => p.PassportNumber).ToArray();
                // Учитываем и отменённые бронирования, чтобы не восстанавливать их при запуске.
                if (await context.BookingPassengers.AnyAsync(bp => bp.Booking.UserId == userId &&
                    bp.Booking.FlightId == flight.Id && passports.Contains(bp.Passenger.PassportNumber)))
                    continue;

                if (flight.DepartureTime <= DateTime.UtcNow)
                {
                    logger.LogWarning("Рейс {Number} уже вылетел. Обновите даты через refresh-demo-flights.sql.",
                        scenario.Number);
                    continue;
                }

                try
                {
                    await bookingService.CreateBookingAsync(new CreateBookingRequest
                    {
                        FlightId = flight.Id,
                        Passengers = scenario.Passengers
                    }, userId);
                }
                catch (InvalidOperationException ex)
                {
                    // После отката транзакции не сохраняем изменения неудачной брони со следующей.
                    context.ChangeTracker.Clear();
                    logger.LogWarning(ex, "Не удалось создать демобронь на рейс {Number}.", scenario.Number);
                }
            }
        }
    }
}
