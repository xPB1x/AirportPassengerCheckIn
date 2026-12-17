using AirportPassengerCheckIn.DTOs;
using AirportPassengerCheckIn.Models.Enums;
using AirportPassengerCheckIn.Services.BoardingPass.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace AirportPassengerCheckIn.Services.BoardingPass
{
    public class BoardingPassGenerator : IBoardingPassGenerator
    {
        private const string Navy = "#102A43";
        private const string Blue = "#1169B1";
        private const string Ice = "#EAF4FC";

        public byte[] Generate(BoardingPassDTO pass)
        {
            var cabin = pass.SeatClass switch
            {
                SeatClass.Economy => "Эконом",
                SeatClass.Comfort => "Комфорт",
                SeatClass.Business => "Бизнес",
                SeatClass.First => "Первый",
                _ => throw new ArgumentOutOfRangeException(nameof(pass.SeatClass))
            };

            return Document.Create(document => document.Page(page =>
            {
                // Высота зависит от длины ФИО и названий городов.
                page.ContinuousSize(560);
                page.DefaultTextStyle(style => style.FontFamily("Lato").FontColor(Navy).FontSize(12));
                page.Content().Column(column =>
                {
                    column.Item().Background(Navy).PaddingHorizontal(20).PaddingVertical(13)
                        .Row(header =>
                        {
                            header.RelativeItem().Text("ПОСАДОЧНЫЙ ТАЛОН").Bold().FontSize(16).FontColor("#FFFFFF");
                            header.ConstantItem(180).AlignRight().Text(pass.FlightNumber)
                                .Bold().FontSize(16).FontColor("#FFFFFF");
                        });

                    column.Item().Padding(20).Row(route =>
                    {
                        route.Spacing(16);
                        Airport(route.RelativeItem(), "ОТКУДА", pass.DepartureAirport, pass.DepartureCity);
                        Airport(route.RelativeItem(), "КУДА", pass.ArrivalAirport, pass.ArrivalCity);
                        route.ConstantItem(104).Background(Blue).Padding(10).Column(seat =>
                        {
                            seat.Item().AlignCenter().Text("МЕСТО").FontSize(9).FontColor("#FFFFFF");
                            seat.Item().AlignCenter().Text(pass.SeatNumber).Bold().FontSize(24).FontColor("#FFFFFF");
                        });
                    });

                    column.Item().PaddingHorizontal(20).PaddingBottom(17).Row(person =>
                    {
                        person.Spacing(16);
                        Field(person.RelativeItem(), "ПАССАЖИР", pass.PassengerName);
                        Field(person.ConstantItem(170), "БРОНИРОВАНИЕ", pass.BookingNumber);
                    });

                    column.Item().Background(Ice).PaddingHorizontal(20).PaddingVertical(15).Row(details =>
                    {
                        Field(details.ConstantItem(182), "ВЫЛЕТ • МЕСТНОЕ ВРЕМЯ",
                            pass.DepartureTime.ToString("dd.MM.yyyy   HH:mm", CultureInfo.InvariantCulture));
                        Field(details.RelativeItem(), "КЛАСС", cabin);
                        Field(details.ConstantItem(170), "РЕГИСТРАЦИЯ",
                            pass.RegistrationType == RegistrationType.Online ? "Онлайн" : "На стойке");
                    });
                });
            })).GeneratePdf();
        }

        private static void Airport(IContainer container, string label, string code, string city)
        {
            container.Column(column =>
            {
                column.Item().Text(label).FontColor(Blue).FontSize(9);
                column.Item().Text(code).Bold().FontSize(26);
                column.Item().Text(city);
            });
        }

        private static void Field(IContainer container, string label, string value)
        {
            container.Column(column =>
            {
                column.Item().Text(label).FontColor(Blue).FontSize(9);
                column.Item().PaddingTop(4).Text(value).Bold();
            });
        }
    }
}
