using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Entities.Admin;
using DotNet8.WebApi.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace DotNet8.WebApi.Services.Admin
{
    /// <summary>Rollen im System. Neue Nutzer sind immer <see cref="User"/>.</summary>
    public static class Roles
    {
        public const string User = "User";
        public const string Admin = "Admin";
        public static readonly string[] All = { User, Admin };
    }

    public static class AdminPolicy
    {
        /// <summary>Schützt alle Endpunkte unter /api/Admin/...</summary>
        public const string Name = "AdminOnly";
    }

    /// <summary>
    /// Rolle und Sperre aller Nutzer, 30 Sekunden im Speicher gehalten. So greift ein
    /// Rollenentzug oder eine Sperre fast sofort, obwohl ein Token 30 Tage gilt.
    /// </summary>
    public class UserAccessCache(IMemoryCache cache, IServiceScopeFactory scopeFactory)
    {
        private const string CacheKey = "admin:user-access";

        private sealed record Snapshot(HashSet<int> Admins, HashSet<int> Suspended);

        private async Task<Snapshot> LoadAsync()
        {
            var snapshot = await cache.GetOrCreateAsync(CacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var rows = await db.Users.AsNoTracking()
                    .Where(u => u.IsSuspended || u.Role == Roles.Admin)
                    .Select(u => new { u.Id, u.IsSuspended, u.Role })
                    .ToListAsync();
                return new Snapshot(
                    rows.Where(r => r.Role == Roles.Admin && !r.IsSuspended).Select(r => r.Id).ToHashSet(),
                    rows.Where(r => r.IsSuspended).Select(r => r.Id).ToHashSet());
            });
            return snapshot!;
        }

        public async Task<bool> IsSuspendedAsync(int userId) => (await LoadAsync()).Suspended.Contains(userId);

        public async Task<bool> IsAdminAsync(int userId) => (await LoadAsync()).Admins.Contains(userId);

        public void Invalidate() => cache.Remove(CacheKey);
    }

    /// <summary>
    /// Zusätzlich zum role-Claim im Token: Die Rolle muss auch in der Datenbank noch Admin sein.
    /// </summary>
    public class CurrentAdminRequirement : IAuthorizationRequirement;

    public class CurrentAdminHandler(UserAccessCache access) : AuthorizationHandler<CurrentAdminRequirement>
    {
        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CurrentAdminRequirement requirement)
        {
            if (context.User.TryGetUserId(out var userId) && await access.IsAdminAsync(userId))
            {
                context.Succeed(requirement);
            }
        }
    }

    /// <summary>
    /// Macht beim Start bestehende Nutzer zu Admins, deren Benutzername in
    /// ADMIN_BOOTSTRAP_USERNAMES steht (kommagetrennt). Legt nie selbst ein Konto an und
    /// kennt kein Passwort. Nach dem ersten erfolgreichen Start kann die Variable wieder weg.
    /// </summary>
    public static class AdminBootstrap
    {
        public const string EnvVar = "ADMIN_BOOTSTRAP_USERNAMES";

        public static async Task<IReadOnlyList<string>> RunAsync(AppDbContext db, IConfiguration configuration, ILogger logger)
        {
            var usernames = (configuration[EnvVar] ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToList();
            if (usernames.Count == 0)
            {
                return Array.Empty<string>();
            }

            var users = await db.Users.Where(u => usernames.Contains(u.Username)).ToListAsync();
            var promoted = new List<string>();
            foreach (var user in users.Where(u => u.Role != Roles.Admin))
            {
                user.Role = Roles.Admin;
                promoted.Add(user.Username);
                db.AdminAuditLogs.Add(new AdminAuditLog
                {
                    Action = "user.role.bootstrap",
                    Target = $"user:{user.Id}",
                    Details = $"{user.Username} über {EnvVar} zum Admin gemacht",
                    AdminUsername = "system",
                    CreatedAt = DateTime.UtcNow
                });
            }
            await db.SaveChangesAsync();

            foreach (var missing in usernames.Except(users.Select(u => u.Username)))
            {
                logger.LogWarning("{EnvVar}: Nutzer '{Username}' gibt es nicht. Erst anlegen, dann neu starten.", EnvVar, missing);
            }
            if (promoted.Count > 0)
            {
                logger.LogWarning("{EnvVar}: {Users} ist jetzt Admin. Die Variable kann wieder entfernt werden.", EnvVar, string.Join(", ", promoted));
            }
            return promoted;
        }
    }
}
