using DotNet8.WebApi.Data;
using DotNet8.WebApi.Dtos;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace DotNet8.WebApi.Services
{
    public class AuthService(AppDbContext context , IConfiguration configuration) : IAuthService
    {   
        public async Task<string?> LoginAsync(UserDto request)
        {
            var user = await context.Users
                .FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user == null)
            {
                return null;
            }
            if (user.IsDemo)
            {
                // Das Demo-Konto hat kein bekanntes Passwort, Anmelden nur über POST /api/Auth/Demo.
                return null;
            }
            if (new PasswordHasher<User>().VerifyHashedPassword(user, user.HashedPassword, request.Password)
                == PasswordVerificationResult.Failed)
            {
                return null;
            }
            if (user.IsSuspended)
            {
                // Im Admin-Dashboard gesperrt.
                return null;
            }
            user.LastLoginAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
            return CreateToken(user);
            
        }

        public const int MinPasswordLength = 8;

        public async Task<User?> RegisterAsync(UserDto request)
        {   
            if (DemoAccountService.IsReservedUsername(request.Username) ||
                await context.Users.AnyAsync(u => u.Username == request.Username))
            {
                return null;
            }
            var user = new User
            {
                Username = request.Username,
                Email = request.Email,
                // Immer "User": die Rolle kommt nie aus der Anfrage, Admins entstehen nur
                // über das Admin-Dashboard oder ADMIN_BOOTSTRAP_USERNAMES.
                Role = Roles.User,
                CreatedAt = DateTime.UtcNow

            };
            var hashedPassword = new PasswordHasher<User>()
                .HashPassword(user, request.Password);
            user.HashedPassword = hashedPassword;
            context.Users.Add(user);
          await  context.SaveChangesAsync();
            return user;
        }


        public string CreateDemoToken(User demoUser, DateTime expiresUtc) =>
            CreateToken(demoUser, expiresUtc, new Claim(DemoAccountService.DemoClaim, "true"));

        public async Task<string?> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
        {
            var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return "Konto nicht gefunden.";
            if (user.IsDemo) return "Im Demo-Konto lässt sich das Passwort nicht ändern.";
            var hasher = new PasswordHasher<User>();
            if (hasher.VerifyHashedPassword(user, user.HashedPassword, currentPassword ?? string.Empty) == PasswordVerificationResult.Failed)
            {
                return "Das aktuelle Passwort stimmt nicht.";
            }
            if ((newPassword ?? string.Empty).Length < MinPasswordLength)
            {
                return $"Das neue Passwort muss mindestens {MinPasswordLength} Zeichen haben.";
            }
            SetPassword(user, newPassword!);
            await context.SaveChangesAsync();
            return null;
        }

        public void SetPassword(User user, string password) =>
            user.HashedPassword = new PasswordHasher<User>().HashPassword(user, password);

        private string CreateToken(User user, DateTime? expiresUtc = null, params Claim[] extraClaims)
        {
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
                new Claim(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                // Wird im Token als "role" geschrieben. Admin-Endpunkte prüfen zusätzlich die Datenbank.
                new Claim("role", string.IsNullOrWhiteSpace(user.Role) ? Roles.User : user.Role)
            };
            claims.AddRange(extraClaims);
            var key = new SymmetricSecurityKey(JwtSigningKey.GetBytes(configuration));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha512);
            var token = new JwtSecurityToken(
                issuer: configuration["AppSettings:Issuer"],
                audience: configuration["AppSettings:Audience"],
                claims: claims,
                expires: expiresUtc ?? DateTime.UtcNow.AddDays(30),
                signingCredentials: creds
            );
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}
