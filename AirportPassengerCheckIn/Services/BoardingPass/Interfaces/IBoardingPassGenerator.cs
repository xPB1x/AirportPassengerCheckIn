using AirportPassengerCheckIn.DTOs;

namespace AirportPassengerCheckIn.Services.BoardingPass.Interfaces
{
    public interface IBoardingPassGenerator
    {
        byte[] Generate(BoardingPassDTO pass);
    }
}
