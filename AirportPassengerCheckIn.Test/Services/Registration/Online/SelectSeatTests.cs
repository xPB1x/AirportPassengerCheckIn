using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Test.Services.Registration.Online;

[TestFixture]
internal class SelectSeatTests : RegistrationTestBase
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task FreeSeat_AssignsOrReplacesSeat(bool hasPreviousSeat)
    {
        var registration = await CreateRegistration(hasPreviousSeat ? await CreateSeat("3B") : null);
        var seat = await CreateSeat();

        var result = await CreateOnlineService().SelectSeatAsync(UserId, Passenger.Id, seat.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That((await ReadRegistration(registration.Id)).SeatId, Is.EqualTo(seat.Id));
    }

    [Test]
    public async Task MissingRegistration_RejectsSelection()
    {
        var seat = await CreateSeat();

        var result = await CreateOnlineService().SelectSeatAsync(UserId, Passenger.Id, seat.Id);

        Assert.That(result.Error, Is.EqualTo(RegistrationError.RegistrationNotActive));
        Assert.That(await Db.Registrations.AnyAsync(), Is.False);
    }

    [Test]
    public async Task UnknownSeat_RejectsSelection()
    {
        await CheckRejected(0, RegistrationError.SeatNotFound);
    }

    [Test]
    public async Task AnotherAircraft_RejectsSelection()
    {
        var aircraft = await TestDataFactory.CreateAircraftAsync(Db, Flight.Aircraft.AircraftType, "TEST-002");
        var seat = await TestDataFactory.CreateSeatAsync(Db, aircraft, "3A");
        await CheckRejected(seat.Id, RegistrationError.SeatBelongsToAnotherAircraft);
    }

    [Test]
    public async Task WrongClass_RejectsSelection()
    {
        var seat = await CreateSeat("1A", SeatClass.Business);
        await CheckRejected(seat.Id, RegistrationError.DifferentSeatClasses);
    }

    [TestCase(RegistrationStatus.Active)]
    [TestCase(RegistrationStatus.Finished)]
    public async Task OccupiedSeat_RejectsSelection(RegistrationStatus status)
    {
        var seat = await CreateSeat();
        await OccupySeat(seat, status);
        await CheckRejected(seat.Id, RegistrationError.SeatOccupied);
    }

    [Test]
    public async Task ClosedWindow_RejectsSelection()
    {
        Clock.SetUtcNow(Flight.DepartureTime);
        await CheckRejected((await CreateSeat()).Id, RegistrationError.RegistrationWindowClosed);
    }

    [Test]
    public async Task OtherUser_CannotChangeSeat()
    {
        await CheckRejected((await CreateSeat()).Id, RegistrationError.NotFound, "other-user");
    }

    private async Task CheckRejected(int seatId, RegistrationError expected, string? userId = null)
    {
        var previous = await CreateSeat("3C");
        var registration = await CreateRegistration(previous);

        var result = await CreateOnlineService().SelectSeatAsync(userId ?? UserId, Passenger.Id, seatId);

        Assert.That(result.Error, Is.EqualTo(expected));
        Assert.That((await ReadRegistration(registration.Id)).SeatId, Is.EqualTo(previous.Id));
    }
}
