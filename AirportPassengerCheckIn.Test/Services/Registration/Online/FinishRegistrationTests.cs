using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Test.Services.Registration.Online;

[TestFixture]
internal class FinishRegistrationTests : RegistrationTestBase
{
    [Test]
    public async Task ValidSelection_FinishesAndKeepsSeat()
    {
        var seat = await CreateSeat();
        var registration = await CreateRegistration(seat);

        var result = await CreateOnlineService().FinishRegistrationAsync(UserId, Passenger.Id);

        var saved = await ReadRegistration(registration.Id);
        Assert.That(result.Succeeded, Is.True);
        Assert.That(saved.Status, Is.EqualTo(RegistrationStatus.Finished));
        Assert.That(saved.SeatId, Is.EqualTo(seat.Id));
    }

    [Test]
    public async Task NoSeat_CannotFinish()
    {
        await CreateRegistration();
        await CheckRejected(RegistrationError.SeatNotSelected);
    }

    [Test]
    public async Task SeatTakenSinceSelection_CannotFinish()
    {
        var seat = await CreateSeat();
        await CreateRegistration(seat);
        await OccupySeat(seat, RegistrationStatus.Finished);
        await CheckRejected(RegistrationError.SeatOccupied);
    }

    [Test]
    public async Task AlreadyFinished_CannotFinishAgain()
    {
        await CreateRegistration(await CreateSeat(), RegistrationStatus.Finished);
        await CheckRejected(RegistrationError.RegistrationNotActive);
    }

    [Test]
    public async Task CancelledBooking_CannotFinish()
    {
        Passenger.Booking.Status = BookingStatus.Cancelled;
        await CreateRegistration(await CreateSeat());
        await CheckRejected(RegistrationError.BookingNotConfirmed);
    }

    [Test]
    public async Task AtDeparture_CannotFinish()
    {
        await CreateRegistration(await CreateSeat());
        Clock.SetUtcNow(Flight.DepartureTime);
        await CheckRejected(RegistrationError.RegistrationWindowClosed);
    }

    private async Task CheckRejected(RegistrationError expected)
    {
        var registration = Passenger.Registration!;
        var result = await CreateOnlineService().FinishRegistrationAsync(UserId, Passenger.Id);

        Assert.That(result.Error, Is.EqualTo(expected));
        var saved = await ReadRegistration(registration.Id);
        Assert.That(saved.Status, Is.EqualTo(registration.Status));
        Assert.That(saved.SeatId, Is.EqualTo(registration.SeatId));
    }
}
