using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.DTOs.ViewModels.Registrations;
using AirportPassengerCheckIn.Logging;
using AirportPassengerCheckIn.Models;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Registration.Interfaces;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Services.Registration.Results.AirportPassengerCheckIn.Services.Results;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AirportPassengerCheckIn.Services.Registration
{
    public class AirportRegistrationService : IAirportRegistrationService
    {
        private readonly ApplicationDbContext _context;
        private readonly TimeProvider _timeProvider;
        private readonly AppLogger _logger;

        public AirportRegistrationService(
            ApplicationDbContext context, 
            TimeProvider timeProvider,
            AppLogger logger)
        {
            _context = context;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        public async Task<RegistrationResult> StartRegistrationAsync(
            string userId, int bookingPassengerId)
        {

            var bookingPassenger = await _context.BookingPassengers
                 .Include(bp => bp.Booking)
                     .ThenInclude(b => b.Flight)
                 .Include(bp => bp.Registrations)
                 .FirstOrDefaultAsync(bp => bp.Id == bookingPassengerId);

            if (bookingPassenger == null)
            {
                _logger.Warn(nameof(StartRegistrationAsync), "Не удалось начать регистрацию: пассажир не найден");
                return RegistrationResult.Failure(
                    RegistrationError.NotFound);
            }

            if (bookingPassenger.Booking.Status != BookingStatus.Confirmed)
            {
                _logger.Warn(nameof(StartRegistrationAsync), "Не удалось начать регистрацию: бронирование не подтверждено");

                return RegistrationResult.Failure(
                    RegistrationError.BookingNotConfirmed);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (!IsRegistrationWindowOpen(bookingPassenger.Booking.Flight.DepartureTime))
            {
                _logger.Warn(nameof(StartRegistrationAsync), "Не удалось начать регистрацию: временное окно регистрации закрыто");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationWindowClosed);
            }

            if (bookingPassenger.Registration != null)
            {
                _logger.Warn(nameof(StartRegistrationAsync), "Не удалось начать регистрацию: регистрация уже существует");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationAlreadyExists);
            }

            var airportEmployeeId = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.AirportEmployeeId)
                .FirstOrDefaultAsync();

            var registration = new Models.Registration
            {
                RegistrationTime = now,
                Type = RegistrationType.Airport,
                Status = RegistrationStatus.Active,
                BookingPassengerId = bookingPassenger.Id,
                AirportEmployeeId = airportEmployeeId
            };

            _context.Registrations.Add(registration);

            await _context.SaveChangesAsync();

            _logger.Info(nameof(StartRegistrationAsync), "Регистрация успешно начата");

            return RegistrationResult.Success();
        }

        public async Task<ContinueOnlineRegistrationResult> GetContinueStepAsync(
            string userId, int bookingPassengerId)
        {
            var bookingPassenger = await _context.BookingPassengers
                .Include(bp => bp.Booking)
                    .ThenInclude(b => b.Flight)
                .Include(bp => bp.Registrations)
                .FirstOrDefaultAsync(bp => bp.Id == bookingPassengerId);

            if (bookingPassenger == null)
            {
                _logger.Warn(nameof(GetContinueStepAsync), 
                    "Не удалось получить шаг для продолжения регистрации: пассажир не найден");

                return ContinueOnlineRegistrationResult.Failure(
                    RegistrationError.NotFound);
            }

            var booking = bookingPassenger!.Booking;
            var flight = booking.Flight;
            var registration = bookingPassenger.Registration;

            if (bookingPassenger.Booking.Status != BookingStatus.Confirmed)
            {
                _logger.Warn(nameof(GetContinueStepAsync), 
                    "Не удалось получить шаг для продолжения регистрации: бронирование не подтверждено");

                return ContinueOnlineRegistrationResult.Failure(
                    RegistrationError.BookingNotConfirmed);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (!IsRegistrationWindowOpen(bookingPassenger.Booking.Flight.DepartureTime))
            {
                _logger.Warn(nameof(GetContinueStepAsync), 
                    "Не удалось получить шаг для продолжения регистрации: временное окно регистрации закрыто");

                return ContinueOnlineRegistrationResult.Failure(
                    RegistrationError.RegistrationWindowClosed);
            }

            if (registration == null || registration.Status != RegistrationStatus.Active)
            {
                _logger.Warn(nameof(GetContinueStepAsync), 
                    "Не удалось получить шаг для продолжения регистрации: регистрации не существует или она не активна");

                return ContinueOnlineRegistrationResult.Failure(
                    RegistrationError.RegistrationNotActive);
            }
            
            if (registration.Type == RegistrationType.Online)
            {
                var airportEmployeeId = await _context.Users
                    .Where(u => u.Id == userId)
                    .Select(u => u.AirportEmployeeId)
                    .FirstOrDefaultAsync();

                _context.Registrations.Remove(registration);

                registration = new Models.Registration
                {
                    RegistrationTime = now,
                    Type = RegistrationType.Airport,
                    Status = RegistrationStatus.Active,
                    BookingPassengerId = bookingPassenger.Id,
                    AirportEmployeeId = airportEmployeeId
                };

                _context.Registrations.Add(registration);

                await _context.SaveChangesAsync();

                _logger.Info(nameof(GetContinueStepAsync), 
                    "Старая онлайн-регистрация удалена и создана новая");

            }

            else if (registration.Type != RegistrationType.Airport)
            {
                _logger.Warn(nameof(GetContinueStepAsync), 
                    "Не удалось получить шаг для продолжения регистрации: неустановленный тип регистрации");

                return ContinueOnlineRegistrationResult.Failure(
                    RegistrationError.InvalidRegistrationType);
            }
            _logger.Info(nameof(GetContinueStepAsync), 
                "Успешно получен шаг регистрации");


            if (registration.SeatId == null)
            {
                return ContinueOnlineRegistrationResult.Success(
                    RegistrationStep.SelectSeat);
            }

            return ContinueOnlineRegistrationResult.Success(
                    RegistrationStep.Confirm);
        }

        public async Task<AvailableSeatsResult> GetAvailableSeatsAsync(
            int bookingPassengerId)
        {
            var bookingPassenger = await _context.BookingPassengers
                .Include(bp => bp.Booking)
                    .ThenInclude(b => b.Flight)
                        .ThenInclude(f => f.Aircraft)
                            .ThenInclude(a => a.Seats)
                .Include(bp => bp.Registrations)
                .FirstOrDefaultAsync(bp =>
                    bp.Id == bookingPassengerId);

            if (bookingPassenger == null)
            {
                _logger.Warn(nameof(GetAvailableSeatsAsync), 
                    "Не удалось получить свободные места: пассажир не найден");

                return AvailableSeatsResult.Failure(
                    RegistrationError.NotFound);
            }

            if (bookingPassenger.Booking.Status != BookingStatus.Confirmed)
            {
                _logger.Warn(nameof(GetAvailableSeatsAsync), 
                    "Не удалось получить свободные места: бронирование не подтверждено");

                return AvailableSeatsResult.Failure(
                    RegistrationError.BookingNotConfirmed);
            }


            if (!IsRegistrationWindowOpen(bookingPassenger.Booking.Flight.DepartureTime))
            {
                _logger.Warn(nameof(GetAvailableSeatsAsync), 
                    "Не удалось получить свободные места: временное окно регистрации закрыто");

                return AvailableSeatsResult.Failure(
                    RegistrationError.RegistrationWindowClosed);
            }

            var registration = bookingPassenger.Registration;

            if (registration == null ||
                registration.Status != RegistrationStatus.Active)
            {
                _logger.Warn(nameof(GetAvailableSeatsAsync), 
                    "Не удалось получить свободные места: регистрации не существует или она не активна");

                return AvailableSeatsResult.Failure(
                    RegistrationError.RegistrationNotActive);
            }

            var flightId = bookingPassenger.Booking.FlightId;

            var occupiedSeatIds = await _context.Registrations
                .Where(r =>
                    r.BookingPassenger.Booking.FlightId == flightId &&
                    r.BookingPassengerId != bookingPassengerId &&
                    r.SeatId != null &&
                    (r.Status == RegistrationStatus.Active ||
                     r.Status == RegistrationStatus.Finished))
                .Select(r => r.SeatId!.Value)
                .ToListAsync();

            var seats = bookingPassenger.Booking.Flight.Aircraft.Seats
                .Where(seat => seat.Class == bookingPassenger.SeatClass)
                .Select(seat => new AvailableSeat
                {
                    Id = seat.Id,
                    SeatNumber = seat.SeatNumber,
                    Class = seat.Class,
                    IsOccupied = occupiedSeatIds.Contains(seat.Id)
                })
                .ToList();

            _logger.Info(nameof(GetAvailableSeatsAsync), 
                "Свободные места успешно получены");

            return AvailableSeatsResult.Success(seats);
        }

        public async Task<RegistrationResult> SelectSeatAsync(
            int bookingPassengerId, int selectedSeatId)
        {
            var bookingPassenger = await _context.BookingPassengers
               .Include(bp => bp.Registrations)
               .Include(bp => bp.Booking)
                   .ThenInclude(b => b.Flight)
               .FirstOrDefaultAsync(bp => bp.Id == bookingPassengerId);

            if (bookingPassenger == null)
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: пассажир не найден");

                return RegistrationResult.Failure(
                    RegistrationError.NotFound);
            }

            var booking = bookingPassenger.Booking;

            if (booking.Status != BookingStatus.Confirmed)
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: бронь не подтверждена");

                return RegistrationResult.Failure(
                    RegistrationError.BookingNotConfirmed);
            }

            var flight = booking.Flight;

            if (!IsRegistrationWindowOpen(bookingPassenger.Booking.Flight.DepartureTime))
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: временное окно регистрации закрыто");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationWindowClosed);
            }

            var registration = bookingPassenger.Registration;
            if (registration == null || registration.Status != RegistrationStatus.Active)
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: регистрации не существует или она не активна");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationNotActive);
            }

            var seat = await _context.Seats.FirstOrDefaultAsync(
                s => s.Id == selectedSeatId);

            if (seat == null)
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: выбранного места не существует");

                return RegistrationResult.Failure(
                    RegistrationError.SeatNotFound);
            }
            if (seat.AircraftId != flight.AircraftId)
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: место привязано к другому самолету");

                return RegistrationResult.Failure(
                    RegistrationError.SeatBelongsToAnotherAircraft);
            }

            if (seat.Class != bookingPassenger.SeatClass)
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: класс места не соответствует месту пассажира");

                return RegistrationResult.Failure(
                    RegistrationError.DifferentSeatClasses);
            }

            var isOccupied = await _context.Registrations
                .AnyAsync(r =>
                    r.BookingPassenger.Booking.Flight.Id == flight.Id &&
                    r.BookingPassengerId != bookingPassengerId &&
                    r.SeatId == seat.Id &&
                    (r.Status == RegistrationStatus.Active || 
                    r.Status == RegistrationStatus.Finished));

            if (isOccupied)
            {
                _logger.Warn(nameof(SelectSeatAsync), 
                    "Не удалось выбрать место пассажиру: место уже занято");

                return RegistrationResult.Failure(
                    RegistrationError.SeatOccupied);
            }

            registration.SeatId = seat.Id;
            await _context.SaveChangesAsync();

            _logger.Info(nameof(SelectSeatAsync), 
                "Место пассажира успешно выбрано");

            return RegistrationResult.Success();
        }

        public async Task<RegistrationResult> FinishRegistrationAsync(
            int bookingPassengerId)
        {
            var bookingPassenger = await _context.BookingPassengers
                .Include(bp => bp.Booking)
                    .ThenInclude(b => b.Flight)
                .Include(bp => bp.Registrations)
                    .ThenInclude(r => r!.Seat)
                .Include(bp => bp.Passenger)
                .FirstOrDefaultAsync(bp => bp.Id == bookingPassengerId);

            if (bookingPassenger == null)
            {
                _logger.Warn(nameof(FinishRegistrationAsync), 
                    "Не удалось завершить регистрацию: пассажир не найден");

                return RegistrationResult.Failure(
                    RegistrationError.NotFound);
            }

            if (bookingPassenger.Booking.Status != BookingStatus.Confirmed)
            {
                _logger.Warn(nameof(FinishRegistrationAsync), 
                    "Не удалось завершить регистрацию: бронь не подтверждена");

                return RegistrationResult.Failure(
                    RegistrationError.BookingNotConfirmed);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var flight = bookingPassenger.Booking.Flight;

            if (!IsRegistrationWindowOpen(bookingPassenger.Booking.Flight.DepartureTime))
            {
                _logger.Warn(nameof(FinishRegistrationAsync), 
                    "Не удалось завершить регистрацию: временное окно регистрации закрыто");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationWindowClosed);
            }

            var registration = bookingPassenger.Registration;

            if (registration == null ||
                registration.Status != RegistrationStatus.Active)
            {
                _logger.Warn(nameof(FinishRegistrationAsync), 
                    "Не удалось завершить регистрацию: регистрации не существует или она не активна");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationNotActive);
            }

            if (registration.SeatId == null)
            {
                _logger.Warn(nameof(FinishRegistrationAsync), 
                    "Не удалось завершить регистрацию: место не выбрано");

                return RegistrationResult.Failure(
                    RegistrationError.SeatNotSelected);
            }

            if (registration.Seat == null ||
                registration.Seat.AircraftId != flight.AircraftId)
            {
                _logger.Warn(nameof(FinishRegistrationAsync), 
                    "Не удалось завершить регистрацию: место привязано к другому самолету");

                return RegistrationResult.Failure(
                    RegistrationError.SeatBelongsToAnotherAircraft);
            }

            var isOccupied = await _context.Registrations.AnyAsync(r =>
                r.SeatId == registration.SeatId &&
                r.BookingPassenger.Booking.FlightId == flight.Id &&
                r.BookingPassengerId != bookingPassengerId &&
                (r.Status == RegistrationStatus.Active ||
                 r.Status == RegistrationStatus.Finished));

            if (isOccupied)
            {
                _logger.Warn(nameof(FinishRegistrationAsync), 
                    "Не удалось завершить регистрацию: место уже занято");

                return RegistrationResult.Failure(
                    RegistrationError.SeatOccupied);
            }

            registration.Status = RegistrationStatus.Finished;

            await _context.SaveChangesAsync();

            _logger.Info(nameof(FinishRegistrationAsync), 
                "Регистрация успешно завершена");

            return RegistrationResult.Success();
        }


        public async Task<RegistrationResult> AddBaggage(
            int bookingPassengerId, BaggageViewModel model)
        {
            var bookingPassenger = await _context.BookingPassengers
                .Include(bp => bp.Booking)
                    .ThenInclude(b => b.Flight)
                .Include(bp => bp.Registrations)
                    .ThenInclude(r => r!.Baggages)
                .FirstOrDefaultAsync(bp => bp.Id == bookingPassengerId);

            if (bookingPassenger == null)
            {
                _logger.Warn(nameof(AddBaggage), 
                    "Не удалось добавить багаж: пассажир не найден");

                return RegistrationResult.Failure(
                    RegistrationError.NotFound);
            }

            if (bookingPassenger.Booking.Status != BookingStatus.Confirmed)
            {
                _logger.Warn(nameof(AddBaggage), 
                    "Не удалось добавить багаж: бронирование не подтверждено");

                return RegistrationResult.Failure(
                    RegistrationError.BookingNotConfirmed);
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var booking = bookingPassenger.Booking;
            var flight = booking.Flight;
            var registration = bookingPassenger.Registration;

            if (!IsRegistrationWindowOpen(flight.DepartureTime))
            {
                _logger.Warn(nameof(AddBaggage), 
                    "Не удалось добавить багаж: временное окно регистрации закрыто");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationWindowClosed);
            }

            if (registration == null)
            {
                _logger.Warn(nameof(AddBaggage), 
                    "Не удалось добавить багаж: регистрации не существует");

                return RegistrationResult.Failure(
                    RegistrationError.RegistrationNotExists);
            }
            if (registration.Status != RegistrationStatus.Finished)
            {
                _logger.Warn(nameof(AddBaggage), 
                    "Не удалось добавить багаж: регистрация не завершена");

                return RegistrationResult.Failure(
                    RegistrationError.InvalidRegistrationType);
            }

            if (bookingPassenger.CountPaidBaggages <= registration.Baggages.Count)
            {
                _logger.Warn(nameof(AddBaggage), 
                    "Не удалось добавить багаж: превышено количество оплаченного багажа");

                return RegistrationResult.Failure(
                    RegistrationError.InvalidPaidBaggagesCount);
            }

            if (model.Weight <= 0 ||
                model.Weight > flight.MaxBaggageWeight)
            {
                _logger.Warn(nameof(AddBaggage), 
                    "Не удалось добавить багаж: недопустимый вес баггажа");

                return RegistrationResult.Failure(
                    RegistrationError.InvalifBaggageWeight);
            }

            var baggage = new Baggage
            {
                Weight = model.Weight,
                IsOversized = model.IsOversized,
                RegistrationId = registration.Id
            };

            _context.Baggages.Add(baggage);

            await _context.SaveChangesAsync();

            _logger.Info(nameof(AddBaggage), 
                "Багаж успешно добавлен");
            return RegistrationResult.Success();
        }

        public async Task<RegistrationResult> CancelRegistrationAsync(
            int bookingPassengerId, int registrationId)
        {
            var bookingPassenger = await _context.BookingPassengers
               .AsNoTracking()
               .Include(bp => bp.Booking)
                   .ThenInclude(b => b.Flight)
               .Include(bp => bp.Registrations)
               .FirstOrDefaultAsync(bp =>
                   bp.Id == bookingPassengerId);

            if (bookingPassenger == null)
            {
                return RegistrationResult.Failure(
                    RegistrationError.NotFound);
            }

            if (bookingPassenger.Booking.Status != BookingStatus.Confirmed)
            {
                return RegistrationResult.Failure(
                    RegistrationError.BookingNotConfirmed);
            }


            if (!IsRegistrationWindowOpen(bookingPassenger.Booking.Flight.DepartureTime))
            {
                return RegistrationResult.Failure(
                    RegistrationError.RegistrationWindowClosed);
            }

            var registration = bookingPassenger.Registration;

            if (registration == null)
            {
                return RegistrationResult.Failure(
                    RegistrationError.NotFound);
            }

            if (registration.Status != RegistrationStatus.Active)
            {
                return RegistrationResult.Failure(
                    RegistrationError.RegistrationNotActive);
            }

            if (registration.Id != registrationId)
                return RegistrationResult.Failure(RegistrationError.RegistrationNotActive);

            return await RegistrationCancellation.CancelActiveAsync(
                _context, registrationId, _timeProvider.GetUtcNow().UtcDateTime);
        }

        public bool IsRegistrationWindowOpen(DateTime departureTime)
        {
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (departureTime <= now || departureTime > now.AddHours(24))
            {
                return false;
            }
            return true;
        }
    }
}
