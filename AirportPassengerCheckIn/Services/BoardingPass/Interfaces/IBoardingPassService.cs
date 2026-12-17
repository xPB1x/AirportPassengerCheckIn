using AirportPassengerCheckIn.DTOs;

namespace AirportPassengerCheckIn.Services.BoardingPass.Interfaces
{
    public interface IBoardingPassService
    {
        Task<BoardingPassDTO?> GetForPassengerAsync(string userId, int bookingPassengerId);
        Task<BoardingPassDTO?> GetForStaffAsync(int bookingPassengerId);
    }
}
