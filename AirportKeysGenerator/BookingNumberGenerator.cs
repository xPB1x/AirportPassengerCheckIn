using System.Security.Cryptography;

namespace AirportKeysGenerator
{
    public class BookingNumberGenerator
    {
        private const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        private const int numberLength = 8;
        public string Generate()
        {
            var characters = new char[numberLength];
            for (int i = 0; i < numberLength; i++)
            {
                characters[i] = alphabet[RandomNumberGenerator.GetInt32(0, alphabet.Length)];
            }
            string number = "BK-" + new string(characters);

            return number;
        }
    }
}
