using AirportPassengerCheckIn.DTOs.ViewModels.Registrations;
using AirportPassengerCheckIn.Services.Registration.Results;
using AirportPassengerCheckIn.Services.Registration.Results.AirportPassengerCheckIn.Services.Results;

namespace AirportPassengerCheckIn.Services.Registration.Interfaces
{
    public interface IAirportRegistrationService
    {
        bool IsRegistrationWindowOpen(DateTime departureTime);
        Task<RegistrationResult> StartRegistrationAsync(
            string userId, int bookingPassengerId);
        Task<ContinueOnlineRegistrationResult> GetContinueStepAsync(
            string userId, int bookingPassengerId);
        Task<AvailableSeatsResult> GetAvailableSeatsAsync(
            int bookingPassengerId);
        Task<RegistrationResult> SelectSeatAsync(
            int bookingPassengerId, int selectedSeatId);
        Task<RegistrationResult> FinishRegistrationAsync(
            int bookingPassengerId);
        Task<RegistrationResult> AddBaggage(
            int bookingPassengerId, BaggageViewModel model);
        Task<RegistrationResult> CancelRegistrationAsync(
            int bookingPassengerId, int registrationId);
    }
}
