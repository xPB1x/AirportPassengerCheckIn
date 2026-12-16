using AirportPassengerCheckIn.Models;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Test.Infrastructure;
using AirportPassengerCheckIn.Tests.Infrastructure;

using AirportPassengerCheckIn.Logging;

namespace AirportPassengerCheckIn.Test.Services.Registration.Online
{
    [TestFixture]
    internal class CheckStartRegistrationTests
    {
        [TestCase(12, RegistrationError.None)]
        [TestCase(25, RegistrationError.RegistrationWindowClosed)]
        [TestCase(-1, RegistrationError.RegistrationWindowClosed)]
        [TestCase(0, RegistrationError.RegistrationWindowClosed)]
        [TestCase(24, RegistrationError.None)]
        public async Task CheckStartRegistrationAsync_ChecksRegistrationWindow(
            int hoursUntilDeparture,
            RegistrationError expectedError)
        {
            using var factory = new TestDbContextFactory();
            await factory.InitializeAsync();
            await using var context = factory.CreateContext();

            var now = new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
            var timeProvider = new FakeTimeProvider(now);

            var departureTime = now.UtcDateTime.AddHours(hoursUntilDeparture);

            var bookingPassenger = await TestDataFactory.CreateBookingPassengerAsync(context, departureTime);
            var service = new OnlineRegistrationService(context, timeProvider, new AppLogger(typeof(OnlineRegistrationService)));

            var result = await service.CheckStartRegistrationAsync("test-user", bookingPassenger.Id);

            Assert.That(result.Error, Is.EqualTo(expectedError));
        }
        [Test]
        public async Task CheckStartRegistrationAsync_OtherUser_ShouldReturnsNotFound()
        {
            using var factory = new TestDbContextFactory();
            await factory.InitializeAsync();
            await using var context = factory.CreateContext();

            var now = new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
            var timeProvider = new FakeTimeProvider(now);

            var departureTime = now.UtcDateTime.AddHours(12);

            var bookingPassenger = await TestDataFactory.CreateBookingPassengerAsync(context, departureTime);
            var service = new OnlineRegistrationService(context, timeProvider, new AppLogger(typeof(OnlineRegistrationService)));

            var result = await service.CheckStartRegistrationAsync("another-user", bookingPassenger.Id);

            Assert.That(result.Error, Is.EqualTo(RegistrationError.NotFound));
        }

        [Test]
        public async Task CheckStartRegistrationAsync_BookingCanceld_ShouldReturnsBookingNotConfirmed()
        {
            using var factory = new TestDbContextFactory();
            await factory.InitializeAsync();
            await using var context = factory.CreateContext();

            var now = new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
            var timeProvider = new FakeTimeProvider(now);

            var departureTime = now.UtcDateTime.AddHours(12);

            var bookingPassenger = await TestDataFactory.CreateBookingPassengerAsync(context, departureTime);
            bookingPassenger.Booking.Status = BookingStatus.Cancelled;

            var service = new OnlineRegistrationService(context, timeProvider, new AppLogger(typeof(OnlineRegistrationService)));

            var result = await service.CheckStartRegistrationAsync("test-user", bookingPassenger.Id);

            Assert.That(result.Error, Is.EqualTo(RegistrationError.BookingNotConfirmed));
        }

        [Test]
        public async Task CheckStartRegistrationAsync_RegistrationExists_ShouldReturnsRegistrationAlreadyActive()
        {
            using var factory = new TestDbContextFactory();
            await factory.InitializeAsync();
            await using var context = factory.CreateContext();

            var now = new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
            var timeProvider = new FakeTimeProvider(now);

            var departureTime = now.UtcDateTime.AddHours(12);

            var bookingPassenger = await TestDataFactory.CreateBookingPassengerAsync(context, departureTime);
            var registration = new Models.Registration
            {
                BookingPassengerId = bookingPassenger.Id,
                RegistrationTime = DateTime.UtcNow,
                Type = RegistrationType.Online,
                Status = RegistrationStatus.Active
            };
            bookingPassenger.Registrations.Add(registration);
            await context.SaveChangesAsync();

            var service = new OnlineRegistrationService(context, timeProvider, new AppLogger(typeof(OnlineRegistrationService)));

            var result = await service.CheckStartRegistrationAsync("test-user", bookingPassenger.Id);

            Assert.That(result.Error, Is.EqualTo(RegistrationError.RegistrationAlreadyActive));
        }
    }
}
