using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Models.Identity;
using AirportPassengerCheckIn.Services.Booking;
using AirportPassengerCheckIn.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AirportPassengerCheckIn.Test.Services
{
    internal class DbInitializerTests
    {
        [Test]
        public async Task DemoBookingsAreCreatedOnceAndKeepCancelledBookings()
        {
            using var factory = new TestDbContextFactory();
            await factory.InitializeAsync();
            await using var db = factory.CreateContext();
            var user = new ApplicationUser { UserName = "demo" };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            var service = new BookingService(db, new BookingNumberService(db));
            await DbInitializer.InitializeAsync(db);
            var departures = await db.Flights.OrderBy(f => f.Id).Select(f => f.DepartureTime).ToListAsync();
            Assert.That(departures, Has.Count.EqualTo(8));
            Assert.That(await db.Flights.AllAsync(f => f.ArrivalTime > f.DepartureTime && f.MaxBaggageWeight == 15m), Is.True);
            Assert.That(await db.Bookings.CountAsync(), Is.Zero);
            await DbInitializer.InitializeBookingsAsync(db, service, user.Id, NullLogger.Instance);
            Assert.That(await db.Bookings.CountAsync(), Is.EqualTo(6));
            var group = await db.Bookings.SingleAsync(b => b.BookingPassengers.Count == 2);
            group.Status = BookingStatus.Cancelled;
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            await DbInitializer.InitializeAsync(db);
            await DbInitializer.InitializeBookingsAsync(db, service, user.Id, NullLogger.Instance);
            Assert.That(await db.Flights.OrderBy(f => f.Id).Select(f => f.DepartureTime).ToListAsync(), Is.EqualTo(departures));
            Assert.That(await db.Bookings.CountAsync(b => b.UserId == user.Id), Is.EqualTo(6));
            Assert.That(await db.Bookings.CountAsync(b => b.Status == BookingStatus.Cancelled), Is.EqualTo(1));
            Assert.That(await db.Passengers.CountAsync(), Is.EqualTo(7));
            Assert.That(await db.BookingPassengers.CountAsync(), Is.EqualTo(7));
            Assert.That(await db.BookingPassengers.CountAsync(bp => bp.SeatClass == SeatClass.Business), Is.EqualTo(2));
            Assert.That(await db.BookingPassengers.SumAsync(bp => bp.CountPaidBaggages), Is.EqualTo(3));
        }

        [Test]
        public async Task MissingSeatsAreAddedWithoutReplacingExistingSeats()
        {
            using var factory = new TestDbContextFactory();
            await factory.InitializeAsync();
            await using var db = factory.CreateContext();
            await DbInitializer.InitializeAsync(db);
            var seats = await db.Seats.Include(s => s.Aircraft).ToListAsync();
            var original = seats.First(s => s.Aircraft.AircraftNumber == "RA-00001" && s.SeatNumber == "1A");
            db.Seats.RemoveRange(seats.Where(s => s.Aircraft.AircraftNumber == "RA-00003" ||
                s.Aircraft.AircraftNumber == "RA-00001" && s.SeatNumber.StartsWith("5")));
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            await DbInitializer.InitializeAsync(db);
            Assert.That(await db.Seats.CountAsync(), Is.EqualTo(5 * 26));
            Assert.That(await db.Seats.CountAsync(s => s.Class == SeatClass.Business), Is.EqualTo(5 * 8));
            Assert.That(await db.Seats.AnyAsync(s => s.Id == original.Id), Is.True);
        }
    }
}
