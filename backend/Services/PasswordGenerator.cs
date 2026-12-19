using System.Security.Cryptography;

namespace DotNet8.WebApi.Services
{
    /// <summary>Erzeugt gut lesbare Startpasswörter für Konten, die ein Admin anlegt.</summary>
    public static class PasswordGenerator
    {
        // Ohne leicht verwechselbare Zeichen wie 0/O, 1/l/I.
        private const string Letters = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
        private const string Digits = "23456789";

        /// <summary>Drei Blöcke à vier Zeichen, z. B. "Kp7m-tR3x-9bWq". Etwa 70 Bit Zufall.</summary>
        public static string Create()
        {
            var alphabet = Letters + Digits;
            var blocks = Enumerable.Range(0, 3).Select(_ =>
                new string(Enumerable.Range(0, 4).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]).ToArray()));
            var password = string.Join('-', blocks);
            // Mindestens eine Ziffer, damit gängige Passwortregeln erfüllt sind.
            return password.Any(char.IsDigit) ? password : password[..^1] + Digits[RandomNumberGenerator.GetInt32(Digits.Length)];
        }
    }
}
