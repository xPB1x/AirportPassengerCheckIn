using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using AirportPassengerCheckIn.Data;
using AirportPassengerCheckIn.DTOs;
using Microsoft.EntityFrameworkCore;
using AirportPassengerCheckIn.DTOs.Bookings;
using System.Security.Claims;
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

            var booking = await bookingQuery
                .Include(b => b.Flight)
                    .ThenInclude(f => f.DepartureAirport)
                .Include(b => b.Flight)
                    .ThenInclude(f => f.ArrivalAirport)
                .Include(b => b.Flight)
                    .ThenInclude(f => f.Aircraft)
                        .ThenInclude(a => a.AircraftType)
                .Include(b => b.BookingPassengers)
                    .ThenInclude(bp => bp.Passenger)
                .Include(b => b.BookingPassengers)
                    .ThenInclude(bp => bp.Registration)
                        .ThenInclude(r => r!.Seat)
                .Where(b => b.BookingNumber == bookingNumber)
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
                        RegistrationStatus = bp.Registration != null ? bp.Registration.Status.ToString() : null,
                        SeatNumber = bp.Registration == null ? null : 
                                        bp.Registration.Seat == null ? null : bp.Registration.Seat.SeatNumber
                    }).ToList()
                }).FirstOrDefaultAsync();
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
            var bookings = await _context.Bookings
                .Where(b => b.BookingPassengers.Any(bp => bp.Passenger.PassportNumber == passportNumber))
                .OrderByDescending(b => b.CreatedAt)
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
                        RegistrationStatus = bp.Registration != null ? bp.Registration.Status.ToString() : null,
                        SeatNumber = bp.Registration == null ? null :
                                        bp.Registration.Seat == null ? null : bp.Registration.Seat.SeatNumber
                    }).ToList()
                })
                .ToListAsync();

            return Ok(bookings);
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
