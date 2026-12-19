using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Entities
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string HashedPassword { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        /// <summary>"User" oder "Admin". Neue Konten sind immer "User", siehe AuthService.RegisterAsync.</summary>
        public string Role { get; set; } = "User";
        /// <summary>Registrierungszeitpunkt (UTC). Null bei Konten aus der Zeit vor dem Admin-Dashboard.</summary>
        public DateTime? CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        /// <summary>Gesperrte Nutzer können sich nicht anmelden, vorhandene Tokens werden abgewiesen.</summary>
        public bool IsSuspended { get; set; }
        public string SuspendedReason { get; set; } = string.Empty;
        /// <summary>
        /// Gemeinsames Demo-Konto. Anmeldung nur über POST /api/Auth/Demo, nie mit Passwort.
        /// Seine Daten werden regelmäßig gelöscht und neu angelegt (DemoAccountService).
        /// </summary>
        public bool IsDemo { get; set; }
    }
}
