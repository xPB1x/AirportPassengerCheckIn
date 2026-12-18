using AirportPassengerCheckIn.Controllers;
using AirportPassengerCheckIn.Logging;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using System.Security.Claims;

namespace AirportPassengerCheckIn.Test.Services.Registration;

internal class SeatSelectionTests : RegistrationTestBase
{
    [TestCase(RegistrationType.Online)]
    [TestCase(RegistrationType.Airport)]
    public async Task WrongClass_ReturnsToSeatSelectionAndKeepsPreviousSeat(RegistrationType type)
    {
        Passenger.SeatClass = SeatClass.Business;
        var business = await CreateSeat("1A", SeatClass.Business);
        var economy = await CreateSeat("3A", SeatClass.Economy);
        var registration = await CreateRegistration(business, type: type);
        var online = CreateOnlineService();
        var airport = new AirportRegistrationService(Db, Clock, new AppLogger(typeof(AirportRegistrationService)));
        var available = type == RegistrationType.Online
            ? await online.GetAvailableSeatsAsync(UserId, Passenger.Id)
            : await airport.GetAvailableSeatsAsync(Passenger.Id);
        Assert.That(available.Seats.Select(s => s.Id), Is.EqualTo(new[] { business.Id }));

        using Controller controller = type == RegistrationType.Online
            ? new OnlineRegistrationController(Db, online)
            : new AirportRegistrationController(Db, airport);
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, UserId) }, "Test"))
        };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, new TestTempDataProvider());

        var result = controller is OnlineRegistrationController passenger
            ? await passenger.ConfirmSelectSeat(Passenger.Id, economy.Id)
            : await ((AirportRegistrationController)controller).ConfirmSelectSeat(Passenger.Id, economy.Id);

        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        var redirect = (RedirectToActionResult)result;
        Assert.That(redirect.ActionName, Is.EqualTo("SelectSeat"));
        Assert.That(redirect.RouteValues!["id"], Is.EqualTo(Passenger.Id));
        Assert.That(controller.TempData["ErrorMessage"], Does.Contain("классу обслуживания"));
        Assert.That((await ReadRegistration(registration.Id)).SeatId, Is.EqualTo(business.Id));
    }

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
