using AirportPassengerCheckIn.Controllers;
using AirportPassengerCheckIn.DTOs.Bookings;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Booking;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;

namespace AirportPassengerCheckIn.Test.Services
{
    internal class BookingApiTests : RegistrationTestBase
    {
        private BookingService Service => new BookingService(Db, new BookingNumberService(Db));

        private CreateBookingRequest Request(params SeatClass[] classes)
        {
            return new CreateBookingRequest
            {
                FlightId = Flight.Id,
                Passengers = classes.Select((seatClass, index) => new CreateBookingPassengerRequest
                {
                    FirstName = "Анна",
                    LastName = "Орлова",
                    PassportNumber = $"DEMO{index}",
                    BirthDate = new DateOnly(2000, 5, 1),
                    SeatClass = seatClass
                }).ToList()
            };
        }

        [Test]
        public async Task MixedBookingReturnsClassAndBaggageInBothQueries()
        {
            Flight.DepartureTime = DateTime.UtcNow.AddHours(5);
            await CreateSeat("1A", SeatClass.Business);
            await CreateSeat("3A");
            await CreateSeat("3B");
            var request = Request(SeatClass.Business, SeatClass.Economy);
            request.Passengers[0].CountPaidBaggages = 2;
            var created = await Service.CreateBookingAsync(request, UserId);
            Db.ChangeTracker.Clear();

            var controller = new BookingsController(Db, Service);
            var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, UserId) }, "Test");
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            };

            var byNumber = await controller.GetBooking(created.BookingNumber);
            var booking = (BookingDTO)((OkObjectResult)byNumber.Result!).Value!;
            var business = booking.Passengers.Single(p => p.PassportNumber == "DEMO0");
            Assert.That(business.SeatClass, Is.EqualTo("Business"));
            Assert.That(business.CountPaidBaggages, Is.EqualTo(2));
            Assert.That(business.RegistrationStatus, Is.Null);
            Assert.That(business.SeatNumber, Is.Null);

            identity.AddClaim(new Claim(ClaimTypes.Role, "AirportEmployee"));
            var byPassport = await controller.GetByPassengerPassport("DEMO1");
            var bookings = (List<BookingDTO>)((OkObjectResult)byPassport.Result!).Value!;
            var economy = bookings.Single().Passengers.Single(p => p.PassportNumber == "DEMO1");
            Assert.That(economy.SeatClass, Is.EqualTo("Economy"));
            Assert.That(economy.CountPaidBaggages, Is.Zero);
        }

        [Test]
        public async Task BookingDetailsShowOnlyTheCurrentRegistration()
        {
            await CreateRegistration(status: RegistrationStatus.Canceled);
            await CreateRegistration(await CreateSeat(), RegistrationStatus.Finished);
            Db.ChangeTracker.Clear();
            var controller = new BookingsController(Db, Service);
            var result = await controller.GetByPassengerPassport(Passenger.Passenger.PassportNumber);
            var bookings = (List<BookingDTO>)((OkObjectResult)result.Result!).Value!;
            var passenger = bookings.Single().Passengers.Single();
            Assert.That(passenger.RegistrationStatus, Is.EqualTo("Finished"));
            Assert.That(passenger.SeatNumber, Is.EqualTo("3A"));
        }

        [Test]
        public async Task ConfirmedBookingConsumesOnlyItsClassUntilCancelled()
        {
            Flight.DepartureTime = DateTime.UtcNow.AddHours(5);
            await CreateSeat();
            await CreateSeat("1A", SeatClass.Business);
            var request = Request(SeatClass.Economy);
            Assert.ThrowsAsync<InvalidOperationException>(() => Service.CreateBookingAsync(request, UserId));
            Passenger.Booking.Status = BookingStatus.Cancelled;
            await Db.SaveChangesAsync();
            var booking = await Service.CreateBookingAsync(request, UserId);
            Assert.That(booking.PassengerCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GroupCannotExceedBusinessCapacityEvenWithFreeEconomySeats()
        {
            Flight.DepartureTime = DateTime.UtcNow.AddHours(5);
            await CreateSeat("1A", SeatClass.Business);
            await CreateSeat("3A");
            await CreateSeat("3B");
            var request = Request(SeatClass.Business, SeatClass.Business);
            Assert.ThrowsAsync<InvalidOperationException>(() => Service.CreateBookingAsync(request, UserId));
            Assert.That(await Db.Bookings.CountAsync(), Is.EqualTo(1));
        }

        [TestCase(null, 0)]
        [TestCase(99, 0)]
        [TestCase(0, -1)]
        public void InvalidPassengerOptionsAreRejected(int? seatClass, int baggage)
        {
            var request = Request(SeatClass.Economy);
            var passenger = request.Passengers.Single();
            passenger.SeatClass = (SeatClass?)seatClass;
            passenger.CountPaidBaggages = baggage;
            Assert.That(Validator.TryValidateObject(passenger, new ValidationContext(passenger), null, true), Is.False);
            Assert.ThrowsAsync<InvalidOperationException>(() => Service.CreateBookingAsync(request, UserId));
        }

        [TestCase("2")]
        [TestCase("\"Business\"")]
        public void AcceptsNumericAndNamedClass(string value)
        {
            var passenger = JsonSerializer.Deserialize<CreateBookingPassengerRequest>(
                "{\"seatClass\":" + value + "}", new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.That(passenger!.SeatClass, Is.EqualTo(SeatClass.Business));
            Assert.That(passenger.CountPaidBaggages, Is.Zero);
        }
    }
}
