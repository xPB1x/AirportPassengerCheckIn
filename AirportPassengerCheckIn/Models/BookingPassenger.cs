using AirportPassengerCheckIn.Models.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace AirportPassengerCheckIn.Models
{
    public class BookingPassenger
    {
        public int Id { get; set; }
        public int BookingId { get; set; }
        public Booking Booking { get; set; } = null!;

        public int PassengerId { get; set; }
        public Passenger Passenger { get; set; } = null!;
        public ICollection<Registration> Registrations { get; set; } = new List<Registration>();
        [NotMapped]
        public Registration? Registration => Registrations.SingleOrDefault(r => r.Status != RegistrationStatus.Canceled);
        public int CountPaidBaggages { get; set; } = 0;
        public SeatClass SeatClass { get; set; }
    }
}
