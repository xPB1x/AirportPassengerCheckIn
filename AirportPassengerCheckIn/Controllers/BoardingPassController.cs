using AirportPassengerCheckIn.DTOs;
using AirportPassengerCheckIn.Services.BoardingPass.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace AirportPassengerCheckIn.Controllers
{
    [Authorize(Roles = "Passenger,AirportEmployee,Admin")]
    public class BoardingPassController : Controller
    {
        private readonly IBoardingPassService _boardingPassService;
        private readonly IBoardingPassGenerator _boardingPassGenerator;

        public BoardingPassController(
            IBoardingPassService boardingPassService,
            IBoardingPassGenerator boardingPassGenerator)
        {
            _boardingPassService = boardingPassService;
            _boardingPassGenerator = boardingPassGenerator;
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Download(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (User.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(userId))
                return Forbid();

            BoardingPassDTO? pass;
            if (User.IsInRole("AirportEmployee") || User.IsInRole("Admin"))
            {
                pass = await _boardingPassService.GetForStaffAsync(id);
            }
            else if (User.IsInRole("Passenger"))
            {
                pass = await _boardingPassService.GetForPassengerAsync(userId, id);
            }
            else
            {
                return Forbid();
            }

            if (pass == null)
                return NotFound();

            var pdf = _boardingPassGenerator.Generate(pass);
            return File(pdf, "application/pdf", $"BoardingPass_{pass.FlightNumber}_{pass.SeatNumber}.pdf");
        }
    }
}
