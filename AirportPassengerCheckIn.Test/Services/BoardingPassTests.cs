using AirportPassengerCheckIn.Controllers;
using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.Models;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.BoardingPass;
using AirportPassengerCheckIn.Test.Infrastructure;
using AirportPassengerCheckIn.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace AirportPassengerCheckIn.Test.Services
{
    internal class BoardingPassTests
    {
        private TestDbContextFactory _factory = null!;
        private ApplicationDbContext _context = null!;
        private FakeTimeProvider _clock = null!;
        private BookingPassenger _passenger = null!;
        private BoardingPassService _service = null!;

        [SetUp]
        public async Task SetUp()
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            _factory = new TestDbContextFactory();
            await _factory.InitializeAsync();
            _context = _factory.CreateContext();
            _clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero));
            _passenger = await TestDataFactory.CreateBookingPassengerAsync(
                _context, _clock.GetUtcNow().UtcDateTime.AddHours(12));
            _service = new BoardingPassService(_context, _clock);
        }

        [TearDown]
        public void TearDown()
        {
            _context?.Dispose();
            _factory?.Dispose();
        }

        private async Task RegisterAsync(RegistrationStatus status = RegistrationStatus.Finished,
            string? seat = "3A", RegistrationType type = RegistrationType.Online,
            BookingPassenger? passenger = null)
        {
            _context.Registrations.Add(new Models.Registration
            {
                BookingPassenger = passenger ?? _passenger,
                RegistrationTime = _clock.GetUtcNow().UtcDateTime,
                Type = type,
                Status = status,
                CancellationDateTime = status == RegistrationStatus.Canceled ? _clock.GetUtcNow().UtcDateTime : null,
                AirportEmployee = type == RegistrationType.Airport
                    ? new AirportEmployee { FirstName = "Анна", LastName = "Орлова", Position = "Агент" } : null,
                Seat = seat == null ? null : new Seat
                {
                    Aircraft = _passenger.Booking.Flight.Aircraft,
                    SeatNumber = seat,
                    Class = SeatClass.Economy
                }
            });
            await _context.SaveChangesAsync();
        }

        private BoardingPassController CreateController(string role, string? userId)
        {
            var identity = new ClaimsIdentity("Test");
            identity.AddClaim(new Claim(ClaimTypes.Role, role));
            if (userId != null)
                identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId));

            return new BoardingPassController(_service, new BoardingPassGenerator())
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
                }
            };
        }

        [Test]
        public async Task OwnerGetsSelectedPassengerAndLocalDepartureAfterReRegistration()
        {
            var flight = _passenger.Booking.Flight;
            flight.DepartureAirport.TimeZoneId = "Europe/Moscow";
            var second = new BookingPassenger
            {
                Booking = _passenger.Booking,
                Passenger = new Passenger
                {
                    FirstName = "Анна", LastName = "Петрова", PassportNumber = "TEST654321",
                    BirthDate = new DateOnly(2000, 5, 1)
                }
            };
            await RegisterAsync(seat: "3B");
            await RegisterAsync(RegistrationStatus.Canceled, null, passenger: second);
            await RegisterAsync(passenger: second);
            var pass = await _service.GetForPassengerAsync(_passenger.Booking.UserId, second.Id);
            Assert.That(pass, Is.Not.Null);
            Assert.That(pass!.PassengerName, Is.EqualTo("Петрова Анна"));
            Assert.That(pass.SeatNumber, Is.EqualTo("3A"));
            Assert.That(pass.BookingNumber, Is.EqualTo(_passenger.Booking.BookingNumber));
            Assert.That(pass.DepartureTime, Is.EqualTo(flight.DepartureTime.AddHours(3)));
        }

        [TestCase("AirportEmployee")]
        [TestCase("Admin")]
        public async Task StaffCanDownloadPass(string role)
        {
            await RegisterAsync(type: RegistrationType.Airport);
            var result = await CreateController(role, "staff").Download(_passenger.Id);
            Assert.That(result, Is.TypeOf<FileContentResult>());
        }

        [TestCase(RegistrationStatus.Active)]
        [TestCase(RegistrationStatus.Canceled)]
        public async Task UnfinishedRegistrationCannotIssuePass(RegistrationStatus status)
        {
            await RegisterAsync(status);
            Assert.That(await _service.GetForStaffAsync(_passenger.Id), Is.Null);
        }

        [Test]
        public async Task MissingSeatCannotIssuePass()
        {
            await RegisterAsync(seat: null);
            Assert.That(await _service.GetForStaffAsync(_passenger.Id), Is.Null);
        }

        [Test]
        public async Task CancelledBookingCannotIssuePass()
        {
            _passenger.Booking.Status = BookingStatus.Cancelled;
            await RegisterAsync();
            Assert.That(await _service.GetForStaffAsync(_passenger.Id), Is.Null);
        }

        [Test]
        public async Task PassUnavailableAtDeparture()
        {
            await RegisterAsync();
            _clock.SetUtcNow(new DateTimeOffset(_passenger.Booking.Flight.DepartureTime));
            Assert.That(await _service.GetForStaffAsync(_passenger.Id), Is.Null);
        }

        [Test]
        public async Task PassengerCannotDownloadAnotherUsersPass()
        {
            await RegisterAsync();
            var result = await CreateController("Passenger", "other").Download(_passenger.Id);
            Assert.That(result, Is.TypeOf<NotFoundResult>());
        }

        [Test]
        public async Task MissingUserIdCannotGrantStaffAccess()
        {
            await RegisterAsync();
            var result = await CreateController("Passenger", null).Download(_passenger.Id);
            Assert.That(result, Is.TypeOf<ForbidResult>());
            Assert.That(await _service.GetForPassengerAsync("", _passenger.Id), Is.Null);
        }

        [Test]
        public async Task OwnerCanDownloadPdfTwiceWithCyrillicName()
        {
            _passenger.Passenger.LastName = "Соловьёв";
            _passenger.Passenger.FirstName = "Артём";
            _passenger.Passenger.MiddleName = null;
            var flight = _passenger.Booking.Flight;
            flight.DepartureAirport.City = "Сочи";
            flight.ArrivalAirport.City = "Санкт-Петербург";
            await RegisterAsync();
            var controller = CreateController("Passenger", _passenger.Booking.UserId);
            for (int i = 0; i < 2; i++)
            {
                var result = await controller.Download(_passenger.Id);
                Assert.That(result, Is.TypeOf<FileContentResult>());
                var file = (FileContentResult)result;
                Assert.That(file.ContentType, Is.EqualTo("application/pdf"));
                Assert.That(file.FileDownloadName, Is.EqualTo($"BoardingPass_{flight.FlightNumber}_3A.pdf"));
                Assert.That(file.FileContents.AsSpan().StartsWith("%PDF-"u8), Is.True);
            }
        }
    }
}
