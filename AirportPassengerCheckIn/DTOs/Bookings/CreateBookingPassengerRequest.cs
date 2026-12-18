using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using AirportPassengerCheckIn.Models.Enums;

namespace AirportPassengerCheckIn.DTOs.Bookings
{
    public class CreateBookingPassengerRequest
    {
        [Required(ErrorMessage = "Укажите имя")]
        [StringLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Укажите фамилию")]
        [StringLength(100)]
        public string LastName { get; set; } = string.Empty;

        [StringLength(100)]
        public string MiddleName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Укажите дату рождения")]
        [DataType(DataType.Date)]
        public DateOnly? BirthDate { get; set; }

        [Required(ErrorMessage = "Укажите номер паспорта")]
        [StringLength(30)]
        public string PassportNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Укажите класс обслуживания")]
        [EnumDataType(typeof(SeatClass), ErrorMessage = "Неизвестный класс обслуживания")]
        [JsonConverter(typeof(JsonStringEnumConverter<SeatClass>))]
        public SeatClass? SeatClass { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Количество мест багажа не может быть отрицательным")]
        public int CountPaidBaggages { get; set; }
    }
}
