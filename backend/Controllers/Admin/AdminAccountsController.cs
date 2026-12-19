using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Entities.Admin;
using DotNet8.WebApi.Extensions;
using DotNet8.WebApi.Services;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Controllers.Admin
{
    public class CreateUserRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        /// <summary>Leer: das Backend erzeugt ein Startpasswort.</summary>
        public string? Password { get; set; }
        /// <summary>Optional: Abo direkt mit anlegen.</summary>
        public int? PlanId { get; set; }
        public bool Trial { get; set; }
    }

    public class RejectRequest
    {
        public string? Note { get; set; }
    }

    /// <summary>Konten anlegen, Kontoanfragen bearbeiten, Passwörter zurücksetzen und Demo-Konto.</summary>
    [ApiController]
    [Route("api/Admin")]
    [Authorize(Policy = AdminPolicy.Name)]
    public class AdminAccountsController(
        AppDbContext db,
        IAuthService authService,
        AdminAuditService audit,
        SystemSettingsService settings,
        DemoAccountService demo) : ControllerBase
    {
        // ---------------------------------------------------------
        // Kontoanfragen
        // ---------------------------------------------------------

        [HttpGet("AccountRequests")]
        public async Task<IActionResult> ListRequests([FromQuery] string? status, CancellationToken ct)
        {
            var query = db.AccountRequests.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(status) && status != "all") query = query.Where(r => r.Status == status);
            var items = await query.OrderByDescending(r => r.CreatedAt).Take(500).ToListAsync(ct);
            var open = await db.AccountRequests.CountAsync(r => r.Status == AccountRequestStatus.Open, ct);
            return Ok(new { open, items });
        }

        /// <summary>Legt für die Anfrage ein Konto an. Das Startpasswort steht nur in dieser Antwort.</summary>
        [HttpPost("AccountRequests/{id:int}/Approve")]
        public async Task<IActionResult> Approve(int id, [FromBody] CreateUserRequest request, CancellationToken ct)
        {
            var entry = await db.AccountRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (entry == null) return NotFound();
            if (entry.Status != AccountRequestStatus.Open) return Conflict(new { detail = "Die Anfrage ist schon bearbeitet." });
            if (string.IsNullOrWhiteSpace(request.Email)) request.Email = entry.Email;

            var (result, created) = await CreateUserAsync(request, ct);
            if (created == null) return result;

            entry.Status = AccountRequestStatus.Approved;
            entry.HandledAt = DateTime.UtcNow;
            entry.HandledBy = AdminName();
            entry.CreatedUserId = created.Value.User.Id;
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("account-request.approve", $"request:{id}", $"{entry.Email} → user:{created.Value.User.Id} ({created.Value.User.Username})");
            return result;
        }

        [HttpPost("AccountRequests/{id:int}/Reject")]
        public async Task<IActionResult> Reject(int id, [FromBody] RejectRequest request, CancellationToken ct)
        {
            var entry = await db.AccountRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (entry == null) return NotFound();
            if (entry.Status != AccountRequestStatus.Open) return Conflict(new { detail = "Die Anfrage ist schon bearbeitet." });
            entry.Status = AccountRequestStatus.Rejected;
            entry.HandledAt = DateTime.UtcNow;
            entry.HandledBy = AdminName();
            entry.Note = (request.Note ?? string.Empty).Trim();
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("account-request.reject", $"request:{id}", $"{entry.Email}: {entry.Note}");
            return Ok(entry);
        }

        [HttpDelete("AccountRequests/{id:int}")]
        public async Task<IActionResult> DeleteRequest(int id, CancellationToken ct)
        {
            var entry = await db.AccountRequests.FirstOrDefaultAsync(r => r.Id == id, ct);
            if (entry == null) return NotFound();
            db.AccountRequests.Remove(entry);
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("account-request.delete", $"request:{id}", entry.Email);
            return NoContent();
        }

        // ---------------------------------------------------------
        // Konten
        // ---------------------------------------------------------

        /// <summary>Legt ein Konto ohne Anfrage an. Das Startpasswort steht nur in dieser Antwort.</summary>
        [HttpPost("Users")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request, CancellationToken ct)
        {
            var (result, created) = await CreateUserAsync(request, ct);
            if (created != null)
            {
                await audit.LogAsync("user.create", $"user:{created.Value.User.Id}", $"{created.Value.User.Username}, {created.Value.User.Email}");
            }
            return result;
        }

        /// <summary>Erzeugt ein neues Passwort, z. B. wenn ein Nutzer seines vergessen hat.</summary>
        [HttpPost("Users/{id:int}/ResetPassword")]
        public async Task<IActionResult> ResetPassword(int id, CancellationToken ct)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user == null) return NotFound();
            if (user.IsDemo) return Conflict(new { detail = "Das Demo-Konto hat kein Passwort." });
            var password = PasswordGenerator.Create();
            authService.SetPassword(user, password);
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("user.password-reset", $"user:{id}", user.Username);
            return Ok(new { user.Id, user.Username, user.Email, password });
        }

        // ---------------------------------------------------------
        // Demo-Konto
        // ---------------------------------------------------------

        [HttpGet("Demo")]
        public async Task<IActionResult> DemoStatus(CancellationToken ct)
        {
            var status = await demo.GetStatusAsync(ct);
            object? counts = null;
            if (status.UserId is int userId)
            {
                counts = new
                {
                    greenAreas = await db.GreenAreas.CountAsync(g => g.UserId == userId, ct),
                    trees = await db.Trees.CountAsync(t => t.UserId == userId, ct),
                    inspections = await db.Inspections.CountAsync(i => i.UserId == userId, ct),
                    images = await db.Images.Join(db.Trees.Where(t => t.UserId == userId), i => i.TreeId, t => t.Id, (i, t) => i.Id).CountAsync(ct),
                    aiRequestsLast24h = await db.AiUsageEvents.CountAsync(e => e.UserId == userId && e.CreatedAt >= DateTime.UtcNow.AddHours(-24), ct),
                    lastLoginAt = await db.Users.Where(u => u.Id == userId).Select(u => u.LastLoginAt).FirstOrDefaultAsync(ct)
                };
            }
            return Ok(new
            {
                status.Enabled,
                status.Available,
                status.UserId,
                status.LastResetAt,
                status.NextResetAt,
                status.ResetHours,
                status.Problem,
                maxAiRequestsPerDay = (int)await settings.GetDecimalAsync(SystemSettingsService.DemoMaxAiRequestsPerDay),
                counts
            });
        }

        [HttpPost("Demo/Reset")]
        public async Task<IActionResult> ResetDemo(CancellationToken ct)
        {
            var userId = await demo.ResetAsync($"Von {AdminName()} im Dashboard zurückgesetzt", ct);
            if (userId == null)
            {
                return Conflict(new { detail = (await demo.GetStatusAsync(ct)).Problem ?? "Das Demo-Konto konnte nicht zurückgesetzt werden." });
            }
            await audit.LogAsync("demo.reset.manual", $"user:{userId}");
            return await DemoStatus(ct);
        }

        // ---------------------------------------------------------

        private async Task<(IActionResult Result, (User User, string Password)? Created)> CreateUserAsync(CreateUserRequest request, CancellationToken ct)
        {
            var username = (request.Username ?? string.Empty).Trim();
            var email = (request.Email ?? string.Empty).Trim();
            if (username.Length is < 3 or > 60) return (BadRequest(new { detail = "Benutzername: 3 bis 60 Zeichen." }), null);
            if (username.Any(char.IsWhiteSpace)) return (BadRequest(new { detail = "Der Benutzername darf keine Leerzeichen enthalten." }), null);
            if (DemoAccountService.IsReservedUsername(username)) return (BadRequest(new { detail = "Dieser Benutzername ist für das Demo-Konto reserviert." }), null);
            if (await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct))
            {
                return (Conflict(new { detail = "Den Benutzernamen gibt es schon." }), null);
            }
            var password = string.IsNullOrWhiteSpace(request.Password) ? PasswordGenerator.Create() : request.Password!;
            if (password.Length < AuthService.MinPasswordLength)
            {
                return (BadRequest(new { detail = $"Das Passwort muss mindestens {AuthService.MinPasswordLength} Zeichen haben." }), null);
            }

            Plan? plan = null;
            if (request.PlanId is int planId)
            {
                plan = await db.Plans.FirstOrDefaultAsync(p => p.Id == planId, ct);
                if (plan == null) return (BadRequest(new { detail = "Tarif nicht gefunden." }), null);
            }

            var user = new User
            {
                Username = username,
                Email = email,
                // Konten aus dem Dashboard sind immer normale Nutzer. Admin wird man nur über "Zum Admin machen".
                Role = Roles.User,
                CreatedAt = DateTime.UtcNow
            };
            authService.SetPassword(user, password);
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);

            if (plan != null)
            {
                var trialDays = (int)await settings.GetDecimalAsync(SystemSettingsService.TrialDays);
                db.UserSubscriptions.Add(new UserSubscription
                {
                    UserId = user.Id,
                    PlanId = plan.Id,
                    Status = request.Trial ? SubscriptionStatus.Trialing : SubscriptionStatus.Active,
                    TrialEndsAt = request.Trial ? DateTime.UtcNow.AddDays(trialDays) : null,
                    StartedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
            }

            return (Ok(new { user.Id, user.Username, user.Email, password }), (user, password));
        }

        private string AdminName() =>
            User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.UniqueName)?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value
            ?? (User.TryGetUserId(out var id) ? $"user:{id}" : "admin");
    }
}
