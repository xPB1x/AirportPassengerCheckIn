using AirportPassengerCheckIn.DTOs.ViewModels.Registrations;
using AirportPassengerCheckIn.Logging;
using AirportPassengerCheckIn.Services.Registration;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Test.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AirportPassengerCheckIn.Test.Services.Registration.Airport;

[TestFixture]
internal class AddBaggageTests : RegistrationTestBase
{
    [TestCase(1500, false, RegistrationType.Airport)]
    [TestCase(2300, false, RegistrationType.Airport)]
    [TestCase(1, false, RegistrationType.Airport)]
    [TestCase(1200, true, RegistrationType.Airport)]
    [TestCase(1500, false, RegistrationType.Online)]
    public async Task WithinAllowance_SavesBaggage(int hundredthsOfKg, bool oversized, RegistrationType type)
    {
        Passenger.CountPaidBaggages = 1;
        var registration = await CreateRegistration(await CreateSeat(), RegistrationStatus.Finished, type);
        var weight = hundredthsOfKg / 100m;

        var result = await AddBaggage(weight, oversized);

        Assert.That(result.Succeeded, Is.True);
        var saved = await Db.Baggages.AsNoTracking().SingleAsync();
        Assert.That(saved.RegistrationId, Is.EqualTo(registration.Id));
        Assert.That(saved.Weight, Is.EqualTo(weight));
        Assert.That(saved.IsOversized, Is.EqualTo(oversized));
    }

    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(2301)]
    public async Task InvalidWeight_DoesNotSaveBaggage(int hundredthsOfKg)
    {
        Passenger.CountPaidBaggages = 1;
        await CreateRegistration(await CreateSeat(), RegistrationStatus.Finished, RegistrationType.Airport);

        var result = await AddBaggage(hundredthsOfKg / 100m);

        Assert.That(result.Error, Is.EqualTo(RegistrationError.InvalifBaggageWeight));
        Assert.That(await Db.Baggages.AnyAsync(), Is.False);
    }

    [TestCase(0)]
    [TestCase(1)]
    public async Task NoRemainingAllowance_DoesNotAddBaggage(int paid)
    {
        Passenger.CountPaidBaggages = paid;
        var registration = await CreateRegistration(await CreateSeat(), RegistrationStatus.Finished);
        if (paid == 1)
        {
            registration.Baggages.Add(new Models.Baggage { Weight = 10m });
            await Db.SaveChangesAsync();
        }

        var result = await AddBaggage(15m);

        Assert.That(result.Error, Is.EqualTo(RegistrationError.InvalidPaidBaggagesCount));
        Assert.That(await Db.Baggages.CountAsync(), Is.EqualTo(paid));
    }

    [Test]
    public async Task UnfinishedRegistration_DoesNotSaveBaggage()
    {
        Passenger.CountPaidBaggages = 1;
        await CreateRegistration(await CreateSeat(), type: RegistrationType.Airport);

        var result = await AddBaggage(10m);

        Assert.That(result.Error, Is.EqualTo(RegistrationError.InvalidRegistrationType));
        Assert.That(await Db.Baggages.AnyAsync(), Is.False);
    }

    private Task<RegistrationResult> AddBaggage(decimal weight, bool oversized = false)
    {
        Db.ChangeTracker.Clear();
        var service = new AirportRegistrationService(Db, Clock, new AppLogger(typeof(AirportRegistrationService)));
        return service.AddBaggage(Passenger.Id, new BaggageViewModel
        {
            BookingPassengerId = Passenger.Id, Weight = weight, IsOversized = oversized
        });
    }
}
