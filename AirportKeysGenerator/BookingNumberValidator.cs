using System;
using System.Collections.Generic;
using System.Text;

namespace AirportKeysGenerator
{
    public class BookingNumberValidator
    {
        public bool IsValid(string bookingNumber)
        {
            if (string.IsNullOrWhiteSpace(bookingNumber)) 
            {
                return false;
            }
            if (!bookingNumber.StartsWith("BK-"))
            {
                return false;
            }
            if (bookingNumber.Length != 11)
            {
                return false;
            }

            return bookingNumber.Substring(3).All(c =>
                char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c));
        }
    }
}
