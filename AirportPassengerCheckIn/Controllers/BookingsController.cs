using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.DTOs;
using Microsoft.EntityFrameworkCore;
using AirportPassengerCheckIn.DTOs.Bookings;
using System.Security.Claims;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.Booking;

namespace AirportPassengerCheckIn.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class BookingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly BookingService _bookingService;
        public BookingsController(ApplicationDbContext context, BookingService bookingService)
        {
            _context = context;
            _bookingService = bookingService;
        }

        [HttpGet("{bookingNumber}")]
        [Authorize]
        public async Task<ActionResult<BookingDTO>> GetBooking(string bookingNumber)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            bool canViewAllBookings = User.IsInRole("Admin") || User.IsInRole("AirportEmployee");

            var bookingQuery = _context.Bookings.AsQueryable();

            if (!canViewAllBookings)
            {
                bookingQuery = bookingQuery.Where(b => b.UserId == userId);
            }

            var booking = await SelectBookings(bookingQuery.Where(b => b.BookingNumber == bookingNumber))
                .FirstOrDefaultAsync();

            if (booking == null)
            {
                return NotFound();
            }
            return Ok(booking);
        }

        [HttpGet("passenger/{passportNumber}")]
        [Authorize(Roles = "AirportEmployee,Admin")]
        public async Task<ActionResult<ICollection<BookingDTO>>> GetByPassengerPassport(string passportNumber)
        {
            var query = _context.Bookings
                .Where(b => b.BookingPassengers.Any(bp => bp.Passenger.PassportNumber == passportNumber))
                .OrderByDescending(b => b.CreatedAt);

            return Ok(await SelectBookings(query).ToListAsync());
        }

        private static IQueryable<BookingDTO> SelectBookings(IQueryable<Models.Booking> bookings)
        {
            return bookings
                .Select(b => new BookingDTO
                {
                    BookingNumber = b.BookingNumber,
                    Status = b.Status.ToString(),
                    CreatedAt = b.CreatedAt,
                    Flight = new FlightDTO
                    {
                        Id = b.Flight.Id,
                        FlightNumber = b.Flight.FlightNumber,
                        DepartureTime = b.Flight.DepartureTime,
                        ArrivalTime = b.Flight.ArrivalTime,
                        DepartureAirport = b.Flight.DepartureAirport.CodeIATA,
                        ArrivalAirport = b.Flight.ArrivalAirport.CodeIATA,
                        AircraftNumber = b.Flight.Aircraft.AircraftNumber,
                        AircraftCompany = b.Flight.Aircraft.AircraftType.Company,
                        AircraftModel = b.Flight.Aircraft.AircraftType.Model
                    },
                    Passengers = b.BookingPassengers.Select(bp => new BookingPassengerDTO
                    {
                        FirstName = bp.Passenger.FirstName,
                        LastName = bp.Passenger.LastName,
                        MiddleName = bp.Passenger.MiddleName,
                        PassportNumber = bp.Passenger.PassportNumber,
                        SeatClass = bp.SeatClass.ToString(),
                        CountPaidBaggages = bp.CountPaidBaggages,
                        RegistrationStatus = bp.Registrations
                            .Where(r => r.Status != RegistrationStatus.Canceled)
                            .Select(r => r.Status.ToString())
                            .FirstOrDefault(),
                        SeatNumber = bp.Registrations
                            .Where(r => r.Status != RegistrationStatus.Canceled)
                            .Select(r => r.Seat == null ? null : r.Seat.SeatNumber)
                            .FirstOrDefault()
                    }).ToList()
                });
        }

        [HttpPatch("{bookingNumber}/cancel")]
        [Authorize]
        public async Task<IActionResult> CancelBooking(string bookingNumber)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null)
            {
                return Unauthorized();
            }

            bool canManageAll = User.IsInRole("Admin") || User.IsInRole("AirportEmployee");

            var cancelled = await _bookingService.CancelBookingAsync(bookingNumber, userId, canManageAll);

            if (!cancelled)
            {
                return NotFound("Booking not found or already cancelled");
            }

            return Ok("Booking successfully cancelled");
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> CreateBooking(
            CreateBookingRequest request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (userId == null)
            {
                return Unauthorized();
            }

            try
            {
                var result = await _bookingService.CreateBookingAsync(request, userId);
                return CreatedAtAction(nameof(GetBooking),
                    new { bookingNumber = result.BookingNumber },
                    result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }
    }
}
