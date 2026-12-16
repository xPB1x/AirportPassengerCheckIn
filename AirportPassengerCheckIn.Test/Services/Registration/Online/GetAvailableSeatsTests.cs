using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Test.Services.Registration.Online;

[TestFixture]
internal class GetAvailableSeatsTests : RegistrationTestBase
{
    [Test]
    public async Task ReturnsOnlySeatsOfAssignedAircraft()
    {
        var economy = await CreateSeat();
        var business = await CreateSeat("1A", SeatClass.Business);
        var other = await TestDataFactory.CreateAircraftAsync(Db, Flight.Aircraft.AircraftType, "TEST-002");
        await TestDataFactory.CreateSeatAsync(Db, other, "3A");
        await CreateRegistration();

        var result = await CreateOnlineService().GetAvailableSeatsAsync(UserId, Passenger.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Seats.Select(s => s.Id), Is.EquivalentTo(new[] { economy.Id, business.Id }));
        Assert.That(result.Seats.All(s => !s.IsOccupied), Is.True);
    }

    [TestCase(RegistrationStatus.Active, true)]
    [TestCase(RegistrationStatus.Finished, true)]
    [TestCase(RegistrationStatus.Canceled, false)]
    public async Task OtherPassengerOnSameFlight_UsesRegistrationStatus(RegistrationStatus status, bool occupied)
    {
        var seat = await CreateSeat();
        await CreateRegistration();
        await OccupySeat(seat, status);

        var result = await CreateOnlineService().GetAvailableSeatsAsync(UserId, Passenger.Id);

        Assert.That(result.Seats.Single().IsOccupied, Is.EqualTo(occupied));
    }

    [Test]
    public async Task SameAircraftOnAnotherFlight_SeatIsFree()
    {
        var seat = await CreateSeat();
        await CreateRegistration();
        var flight = await TestDataFactory.CreateFlightAsync(Db, Flight, "TEST-200", Flight.DepartureTime.AddHours(6));
        var booking = new Models.Booking
        {
            Flight = flight, UserId = UserId, BookingNumber = "TESTBOOKING002",
            CreatedAt = Clock.GetUtcNow().UtcDateTime, Status = BookingStatus.Confirmed
        };
        await OccupySeat(seat, RegistrationStatus.Finished, booking);

        var result = await CreateOnlineService().GetAvailableSeatsAsync(UserId, Passenger.Id);

        Assert.That(result.Seats.Single().IsOccupied, Is.False);
    }

    [Test]
    public async Task OwnSeat_IsNotOccupiedByAnotherPassenger()
    {
        await CreateRegistration(await CreateSeat());

        var result = await CreateOnlineService().GetAvailableSeatsAsync(UserId, Passenger.Id);

        Assert.That(result.Seats.Single().IsOccupied, Is.False);
    }

    [Test]
    public async Task MissingRegistration_ReturnsNotActive()
    {
        var result = await CreateOnlineService().GetAvailableSeatsAsync(UserId, Passenger.Id);

        Assert.That(result.Error, Is.EqualTo(RegistrationError.RegistrationNotActive));
        Assert.That(result.Seats, Is.Empty);
    }
}
