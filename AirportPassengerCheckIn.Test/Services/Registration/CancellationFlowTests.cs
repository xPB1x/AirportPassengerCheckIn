using AirportPassengerCheckIn.Controllers;
using AirportPassengerCheckIn.Logging;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AirportPassengerCheckIn.Test.Services.Registration;

internal class CancellationFlowTests : RegistrationTestBase
{
    [TestCase(RegistrationType.Online)]
    [TestCase(RegistrationType.Airport)]
    public async Task CancelOnePassengerAndRestart_StaleFormCannotCancelNewRegistration(RegistrationType type)
    {
        var original = await CreateRegistration(await CreateSeat(), type: type);
        var other = await TestDataFactory.CreateAdditionalPassengerAsync(Db, Passenger.Booking);
        var companion = await CreateRegistration(await CreateSeat("3B"), passenger: other);
        var online = CreateOnlineService();
        var airport = new AirportRegistrationService(Db, Clock, new AppLogger(typeof(AirportRegistrationService)));
        using Controller controller = type == RegistrationType.Online
            ? new OnlineRegistrationController(Db, online)
            : new AirportRegistrationController(Db, airport);
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, UserId) }, "Test"))
        };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new TestTempDataProvider());

        Task<IActionResult> Submit() => controller is OnlineRegistrationController passenger
            ? passenger.CancelRegistration(Passenger.Id, original.Id)
            : ((AirportRegistrationController)controller).CancelRegistration(Passenger.Id, original.Id);

        var redirect = (RedirectToActionResult)await Submit();
        Assert.That(controller.TempData["SuccessMessage"], Is.Not.Null);
        Assert.That(redirect.ActionName, Is.EqualTo(type == RegistrationType.Online ? "OnlineBookings" : "BookingSearch"));
        if (type == RegistrationType.Airport)
            Assert.That(controller.TempData["SearchPassport"], Is.EqualTo(Passenger.Passenger.PassportNumber));
        var saved = await ReadRegistration(original.Id);
        Assert.That(saved.Status, Is.EqualTo(RegistrationStatus.Canceled));
        Assert.That(saved.SeatId, Is.Null);
        Assert.That(saved.CancellationDateTime, Is.EqualTo(Clock.GetUtcNow().UtcDateTime));
        Assert.That((await ReadRegistration(companion.Id)).SeatId, Is.EqualTo(companion.SeatId));
        Assert.That((await Db.Bookings.SingleAsync()).Status, Is.EqualTo(BookingStatus.Confirmed));

        var started = type == RegistrationType.Online
            ? await online.StartRegistrationAsync(UserId, Passenger.Id)
            : await airport.StartRegistrationAsync(UserId, Passenger.Id);
        Assert.That(started.Succeeded, Is.True);
        await Submit();
        Assert.That(controller.TempData["ErrorMessage"], Is.Not.Null);
        var active = await Db.Registrations.AsNoTracking().SingleAsync(r =>
            r.BookingPassengerId == Passenger.Id && r.Status == RegistrationStatus.Active);
        Assert.That(active.Id, Is.Not.EqualTo(original.Id));
    }

    [Test]
    public async Task AirportCannotCancelFinishedRegistration()
    {
        var finished = await CreateRegistration(await CreateSeat(), RegistrationStatus.Finished, RegistrationType.Airport);
        var service = new AirportRegistrationService(Db, Clock, new AppLogger(typeof(AirportRegistrationService)));
        var result = await service.CancelRegistrationAsync(Passenger.Id, finished.Id);
        Assert.That(result.Succeeded, Is.False);
        Assert.That((await ReadRegistration(finished.Id)).Status, Is.EqualTo(RegistrationStatus.Finished));
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
