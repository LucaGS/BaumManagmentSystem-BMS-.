using System.ComponentModel.DataAnnotations;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Dtos;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Extensions;
using DotNet8.WebApi.Services;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Controllers
{
    public class AccountRequestDto
    {
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Company { get; set; }
        public string? Phone { get; set; }
        public string? Message { get; set; }
        /// <summary>Honeypot: Menschen sehen das Feld nicht. Ist es gefüllt, war es ein Bot.</summary>
        public string? Website { get; set; }
    }

    public class ChangePasswordDto
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    /// <summary>Anmeldung, Kontoanfrage, Demo-Zugang und eigenes Passwort.</summary>
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController(
        IAuthService authService,
        AppDbContext db,
        SystemSettingsService settings,
        DemoAccountService demo,
        IConfiguration configuration,
        ILogger<AuthController> logger) : ControllerBase
    {
        public const string AccountRequestRateLimitPolicy = "account-requests";
        public const string DemoRateLimitPolicy = "demo-login";
        /// <summary>Notausgang für Tests und lokale Entwicklung: Auth__SelfSignupEnabled=true.</summary>
        public const string SelfSignupConfigKey = "Auth:SelfSignupEnabled";
        public static readonly TimeSpan DemoTokenLifetime = TimeSpan.FromHours(24);

        /// <summary>Was die Login- und Startseite anbieten soll.</summary>
        [HttpGet("Options")]
        public async Task<IActionResult> Options()
        {
            var status = await demo.GetStatusAsync();
            return Ok(new
            {
                selfSignup = await SelfSignupEnabledAsync(),
                accountRequests = true,
                demo = status.Available
            });
        }

        [HttpPost("Register")]
        public async Task<ActionResult<User>> Register(UserDto request)
        {
            if (!await SelfSignupEnabledAsync())
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { detail = "Selbst registrieren ist abgeschaltet. Bitte ein Konto anfragen." });
            }
            var user = await authService.RegisterAsync(request);
            if (user == null)
            {
                return BadRequest("User already exists");
            }
            var token = await authService.LoginAsync(request);
            return Ok(new { token });
        }

        [HttpPost("Login")]
        public async Task<ActionResult<string>>Login(UserDto request)
        {
            var token = await authService.LoginAsync(request);
            if(token == null)
            {
                return BadRequest("Wrong credentials");
            }
            return Ok(new {token});
        }

        /// <summary>Konto anfragen. Ein Admin legt das Konto danach im Admin-Dashboard an.</summary>
        [HttpPost("RequestAccount")]
        [EnableRateLimiting(AccountRequestRateLimitPolicy)]
        public async Task<IActionResult> RequestAccount([FromBody] AccountRequestDto request)
        {
            var name = Clean(request.Name, 120);
            var email = Clean(request.Email, 200);
            if (!string.IsNullOrWhiteSpace(request.Website))
            {
                // Bot: so tun, als hätte es geklappt.
                logger.LogInformation("Kontoanfrage mit ausgefülltem Honeypot verworfen.");
                return Accepted(new { received = true });
            }
            if (name.Length == 0) return BadRequest(new { detail = "Bitte einen Namen angeben." });
            if (email.Length == 0 || !new EmailAddressAttribute().IsValid(email) || !email.Contains('.'))
            {
                return BadRequest(new { detail = "Bitte eine gültige E-Mail-Adresse angeben." });
            }

            // Mehrfach abgeschickt: die offene Anfrage aktualisieren statt eine zweite anzulegen.
            var normalized = email.ToLowerInvariant();
            var existing = await db.AccountRequests
                .FirstOrDefaultAsync(r => r.Status == AccountRequestStatus.Open && r.Email == normalized);
            var entry = existing ?? new AccountRequest { Email = normalized, CreatedAt = DateTime.UtcNow };
            entry.Name = name;
            entry.Company = Clean(request.Company, 160);
            entry.Phone = Clean(request.Phone, 60);
            entry.Message = Clean(request.Message, 2000);
            entry.IpAddress = AdminAuditService.ClientIp(HttpContext);
            if (existing == null) db.AccountRequests.Add(entry);
            await db.SaveChangesAsync();
            return Accepted(new { received = true });
        }

        /// <summary>Meldet im gemeinsamen Demo-Konto an. Kein Passwort nötig.</summary>
        [HttpPost("Demo")]
        [EnableRateLimiting(DemoRateLimitPolicy)]
        public async Task<IActionResult> Demo(CancellationToken ct)
        {
            if (!await demo.IsEnabledAsync())
            {
                return NotFound(new { detail = "Der Demo-Zugang ist gerade abgeschaltet." });
            }
            var user = await demo.EnsureDemoUserAsync(ct);
            if (user == null)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { detail = "Der Demo-Zugang ist gerade nicht verfügbar." });
            }
            user.LastLoginAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            var status = await demo.GetStatusAsync(ct);
            return Ok(new
            {
                token = authService.CreateDemoToken(user, DateTime.UtcNow.Add(DemoTokenLifetime)),
                nextResetAt = status.NextResetAt
            });
        }

        /// <summary>Angemeldetes Konto, unter anderem ob es das Demo-Konto ist.</summary>
        [Authorize]
        [HttpGet("Me")]
        public async Task<IActionResult> Me(CancellationToken ct)
        {
            if (!User.TryGetUserId(out var userId)) return Unauthorized();
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            if (user == null) return Unauthorized();
            DateTime? nextResetAt = null;
            if (user.IsDemo) nextResetAt = (await demo.GetStatusAsync(ct)).NextResetAt;
            return Ok(new { user.Id, user.Username, user.Email, user.IsDemo, nextResetAt });
        }

        [Authorize]
        [HttpPost("ChangePassword")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto request)
        {
            if (!User.TryGetUserId(out var userId)) return Unauthorized();
            var problem = await authService.ChangePasswordAsync(userId, request.CurrentPassword, request.NewPassword);
            // 400 statt 403: Die App meldet bei 403 ab.
            return problem == null ? NoContent() : BadRequest(new { detail = problem });
        }

        private async Task<bool> SelfSignupEnabledAsync() =>
            string.Equals(configuration[SelfSignupConfigKey], "true", StringComparison.OrdinalIgnoreCase) ||
            await settings.GetDecimalAsync(SystemSettingsService.SelfSignupEnabled) >= 1;

        private static string Clean(string? value, int max)
        {
            var trimmed = (value ?? string.Empty).Trim();
            return trimmed.Length <= max ? trimmed : trimmed[..max];
        }
    }
}
