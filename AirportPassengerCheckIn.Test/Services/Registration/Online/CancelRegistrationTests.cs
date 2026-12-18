using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Test.Services.Registration.Online;

[TestFixture]
internal class CancelRegistrationTests : RegistrationTestBase
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task ActiveRegistration_RecordsTimeAndReleasesSeat(bool hasSeat)
    {
        var registration = await CreateRegistration(hasSeat ? await CreateSeat() : null);

        var result = await CreateOnlineService().CancelRegistrationAsync(UserId, Passenger.Id, registration.Id);

        var saved = await ReadRegistration(registration.Id);
        Assert.That(result.Succeeded, Is.True);
        Assert.That(saved.Status, Is.EqualTo(RegistrationStatus.Canceled));
        Assert.That(saved.CancellationDateTime, Is.EqualTo(Clock.GetUtcNow().UtcDateTime));
        Assert.That(saved.SeatId, Is.Null);
    }

    [Test]
    public async Task FinishedRegistration_CannotCancel()
    {
        var registration = await CreateRegistration(await CreateSeat(), RegistrationStatus.Finished);
        await CheckRejected(registration, RegistrationError.RegistrationNotActive);
    }

    [Test]
    public async Task AlreadyCanceled_KeepsOriginalCancellationTime()
    {
        var registration = await CreateRegistration(status: RegistrationStatus.Canceled);
        await CheckRejected(registration, RegistrationError.NotFound);
    }

    [Test]
    public async Task OtherUser_CannotCancel()
    {
        var registration = await CreateRegistration(await CreateSeat());
        await CheckRejected(registration, RegistrationError.NotFound, "other-user");
    }

    [Test]
    public async Task ClosedWindow_CannotCancel()
    {
        var registration = await CreateRegistration(await CreateSeat());
        Clock.SetUtcNow(Flight.DepartureTime);
        await CheckRejected(registration, RegistrationError.RegistrationWindowClosed);
    }

    [Test]
    public async Task AirportRegistration_CannotCancelOnline()
    {
        var registration = await CreateRegistration(await CreateSeat(), type: RegistrationType.Airport);
        await CheckRejected(registration, RegistrationError.InvalidRegistrationType);
    }

    private async Task CheckRejected(Models.Registration registration, RegistrationError expected,
        string? userId = null)
    {
        var result = await CreateOnlineService().CancelRegistrationAsync(userId ?? UserId, Passenger.Id, registration.Id);

        Assert.That(result.Error, Is.EqualTo(expected));
        var saved = await ReadRegistration(registration.Id);
        Assert.That(saved.Status, Is.EqualTo(registration.Status));
        Assert.That(saved.SeatId, Is.EqualTo(registration.SeatId));
        Assert.That(saved.CancellationDateTime, Is.EqualTo(registration.CancellationDateTime));
    }
}
