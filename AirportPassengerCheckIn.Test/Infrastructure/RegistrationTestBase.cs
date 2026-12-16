using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.Logging;
using AirportPassengerCheckIn.Models;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration;
using AirportPassengerCheckIn.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Test.Infrastructure;

internal abstract class RegistrationTestBase
{
    private TestDbContextFactory _factory = null!;
    protected ApplicationDbContext Db = null!;
    protected FakeTimeProvider Clock = null!;
    protected BookingPassenger Passenger = null!;
    protected Flight Flight => Passenger.Booking.Flight;
    protected string UserId => Passenger.Booking.UserId;

    [SetUp]
    public async Task SetUp()
    {
        _factory = new TestDbContextFactory();
        await _factory.InitializeAsync();
        Db = _factory.CreateContext();
        Clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero));
        Passenger = await TestDataFactory.CreateBookingPassengerAsync(
            Db, Clock.GetUtcNow().UtcDateTime.AddHours(12));
    }

    [TearDown]
    public void TearDown()
    {
        Db?.Dispose();
        _factory?.Dispose();
    }

    protected Task<Seat> CreateSeat(string number = "3A", SeatClass seatClass = SeatClass.Economy)
        => TestDataFactory.CreateSeatAsync(Db, Flight.Aircraft, number, seatClass);

    protected Task<Registration> CreateRegistration(Seat? seat = null,
        RegistrationStatus status = RegistrationStatus.Active,
        RegistrationType type = RegistrationType.Online,
        BookingPassenger? passenger = null)
        => TestDataFactory.CreateRegistrationAsync(Db, passenger ?? Passenger,
            Clock.GetUtcNow().UtcDateTime.AddMinutes(-5), seat, status, type);

    protected async Task OccupySeat(Seat seat, RegistrationStatus status, Booking? booking = null)
    {
        var other = await TestDataFactory.CreateAdditionalPassengerAsync(Db, booking ?? Passenger.Booking);
        await CreateRegistration(seat, status, passenger: other);
    }

    protected OnlineRegistrationService CreateOnlineService()
    {
        Db.ChangeTracker.Clear();
        return new OnlineRegistrationService(Db, Clock, new AppLogger(typeof(OnlineRegistrationService)));
    }

    protected Task<Registration> ReadRegistration(int id)
        => Db.Registrations.AsNoTracking().SingleAsync(r => r.Id == id);
}
