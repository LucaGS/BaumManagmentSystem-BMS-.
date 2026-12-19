using DotNet8.WebApi.Dtos;
using DotNet8.WebApi.Entities;

namespace DotNet8.WebApi.Services
{
    public interface IAuthService
    {
        Task<User?> RegisterAsync(UserDto request);
        Task<string?> LoginAsync(UserDto request);
        /// <summary>Token für das gemeinsame Demo-Konto, kürzer gültig und mit Claim "demo".</summary>
        string CreateDemoToken(User demoUser, DateTime expiresUtc);
        /// <summary>Ändert das eigene Passwort. Gibt eine Fehlermeldung zurück oder null bei Erfolg.</summary>
        Task<string?> ChangePasswordAsync(int userId, string currentPassword, string newPassword);
        /// <summary>Setzt das Passwort ohne das alte zu kennen (nur Admin).</summary>
        void SetPassword(User user, string password);
    }
}
