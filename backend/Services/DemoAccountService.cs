using System.Globalization;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Entities.Admin;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Services
{
    public record DemoStatus(
        bool Enabled,
        bool Available,
        int? UserId,
        DateTime? LastResetAt,
        DateTime? NextResetAt,
        int ResetHours,
        string? Problem);

    /// <summary>
    /// Gemeinsames Demo-Konto: anlegen, Beispieldaten einspielen und regelmäßig zurücksetzen.
    /// Löscht ausschließlich Daten, deren UserId dem Konto mit <see cref="User.IsDemo"/> gehört.
    /// </summary>
    public class DemoAccountService(AppDbContext db, SystemSettingsService settings, ILogger<DemoAccountService> logger)
    {
        public const string DemoUsername = "demo";
        public const string DemoClaim = "demo";
        /// <summary>Interner Schlüssel in SystemSettings, nicht im Dashboard editierbar.</summary>
        public const string LastResetKey = "demo.lastResetAt";

        // Ein Zurücksetzen zur Zeit, auch wenn Hintergrunddienst und Login gleichzeitig auslösen.
        private static readonly SemaphoreSlim ResetLock = new(1, 1);

        public static bool IsReservedUsername(string? username) =>
            string.Equals((username ?? string.Empty).Trim(), DemoUsername, StringComparison.OrdinalIgnoreCase);

        public async Task<bool> IsEnabledAsync() => await settings.GetDecimalAsync(SystemSettingsService.DemoEnabled) >= 1;

        public async Task<int> ResetHoursAsync() => Math.Max(1, (int)await settings.GetDecimalAsync(SystemSettingsService.DemoResetHours));

        public Task<User?> FindDemoUserAsync(CancellationToken ct = default) =>
            db.Users.FirstOrDefaultAsync(u => u.IsDemo, ct);

        public async Task<DateTime?> LastResetAtAsync()
        {
            var raw = (await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == LastResetKey))?.Value;
            return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var value)
                ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
                : null;
        }

        public async Task<DemoStatus> GetStatusAsync(CancellationToken ct = default)
        {
            var enabled = await IsEnabledAsync();
            var hours = await ResetHoursAsync();
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.IsDemo, ct);
            var last = await LastResetAtAsync();
            var problem = user == null && await UsernameTakenByRealUserAsync(ct)
                ? $"Der Benutzername \"{DemoUsername}\" gehört einem echten Konto. Das Demo-Konto wird deshalb nicht angelegt."
                : null;
            return new DemoStatus(enabled, enabled && problem == null, user?.Id, last, last?.AddHours(hours), hours, problem);
        }

        public async Task<bool> IsResetDueAsync()
        {
            if (!await IsEnabledAsync()) return false;
            var last = await LastResetAtAsync();
            if (last == null || await FindDemoUserAsync() == null) return true;
            return DateTime.UtcNow - last.Value >= TimeSpan.FromHours(await ResetHoursAsync());
        }

        /// <summary>Liefert das Demo-Konto und legt es samt Beispieldaten an, falls es fehlt.</summary>
        public async Task<User?> EnsureDemoUserAsync(CancellationToken ct = default)
        {
            var user = await FindDemoUserAsync(ct);
            if (user != null) return user;
            await ResetAsync("Demo-Konto angelegt", ct);
            return await FindDemoUserAsync(ct);
        }

        /// <summary>
        /// Löscht alle Daten des Demo-Kontos und spielt die Beispieldaten neu ein.
        /// Gibt die Nutzer-ID zurück oder null, wenn kein Demo-Konto angelegt werden kann.
        /// </summary>
        public async Task<int?> ResetAsync(string reason, CancellationToken ct = default)
        {
            await ResetLock.WaitAsync(ct);
            try
            {
                var user = await db.Users.FirstOrDefaultAsync(u => u.IsDemo, ct);
                if (user == null)
                {
                    if (await UsernameTakenByRealUserAsync(ct))
                    {
                        logger.LogWarning("Demo-Konto nicht angelegt: Der Benutzername '{Username}' gehört einem echten Konto.", DemoUsername);
                        return null;
                    }
                    user = new User
                    {
                        Username = DemoUsername,
                        Email = "demo@example.com",
                        Role = Roles.User,
                        IsDemo = true,
                        CreatedAt = DateTime.UtcNow
                    };
                    // Zufallspasswort, das niemand kennt: Anmelden geht nur über POST /api/Auth/Demo.
                    user.HashedPassword = new PasswordHasher<User>().HashPassword(user, Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));
                    db.Users.Add(user);
                    await db.SaveChangesAsync(ct);
                }

                // Sicherheitsnetz: Das Konto muss ein Demo-Konto und kein Admin sein, bevor irgendetwas gelöscht wird.
                if (!user.IsDemo || user.Role == Roles.Admin)
                {
                    logger.LogError("Demo-Zurücksetzen abgebrochen: Konto {UserId} ist kein reines Demo-Konto.", user.Id);
                    return null;
                }

                var relational = db.Database.IsRelational();
                await using var transaction = relational ? await db.Database.BeginTransactionAsync(ct) : null;

                await DeleteDataAsync(user.Id, ct);
                await DemoSeedData.SeedAsync(db, user.Id, DateTime.UtcNow, ct);
                user.IsSuspended = false;
                user.SuspendedReason = string.Empty;

                var stamp = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
                var setting = await db.SystemSettings.FirstOrDefaultAsync(s => s.Key == LastResetKey, ct);
                if (setting == null) db.SystemSettings.Add(new SystemSetting { Key = LastResetKey, Value = stamp, UpdatedAt = DateTime.UtcNow });
                else
                {
                    setting.Value = stamp;
                    setting.UpdatedAt = DateTime.UtcNow;
                }
                db.AdminAuditLogs.Add(new AdminAuditLog
                {
                    Action = "demo.reset",
                    Target = $"user:{user.Id}",
                    Details = reason,
                    AdminUsername = "system",
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync(ct);
                if (transaction != null) await transaction.CommitAsync(ct);

                logger.LogInformation("Demo-Konto {UserId} zurückgesetzt ({Reason}).", user.Id, reason);
                return user.Id;
            }
            finally
            {
                ResetLock.Release();
            }
        }

        private async Task<bool> UsernameTakenByRealUserAsync(CancellationToken ct) =>
            await db.Users.AnyAsync(u => !u.IsDemo && u.Username.ToLower() == DemoUsername, ct);

        /// <summary>Entfernt alles, was dem Demo-Konto gehört. Jede Abfrage filtert auf diese eine UserId.</summary>
        private async Task DeleteDataAsync(int userId, CancellationToken ct)
        {
            var inspections = await db.Inspections
                .Where(i => i.UserId == userId)
                .Include(i => i.CrownInspection)
                .Include(i => i.TrunkInspection)
                .Include(i => i.StemBaseInspection)
                .Include(i => i.ArboriculturalMeasures)
                .ToListAsync(ct);
            foreach (var inspection in inspections) inspection.ArboriculturalMeasures.Clear();
            db.Inspections.RemoveRange(inspections);

            var treeIds = await db.Trees.Where(t => t.UserId == userId).Select(t => t.Id).ToListAsync(ct);
            db.Images.RemoveRange(await db.Images.Where(i => treeIds.Contains(i.TreeId)).ToListAsync(ct));
            db.Trees.RemoveRange(await db.Trees.Where(t => t.UserId == userId).ToListAsync(ct));
            db.GreenAreaShareLinks.RemoveRange(await db.GreenAreaShareLinks.Where(l => l.UserId == userId).ToListAsync(ct));
            db.GreenAreas.RemoveRange(await db.GreenAreas.Where(g => g.UserId == userId).ToListAsync(ct));
            db.ArboriculturalMeasures.RemoveRange(await db.ArboriculturalMeasures.Where(m => m.UserId == userId).ToListAsync(ct));
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Prüft regelmäßig, ob das Demo-Konto zurückgesetzt werden muss.</summary>
    public class DemoResetBackgroundService(IServiceScopeFactory scopeFactory, ILogger<DemoResetBackgroundService> logger) : BackgroundService
    {
        private static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try
            {
                // Nicht den Start blockieren; Migrationen und Seeder laufen vorher.
                await Task.Delay(StartDelay, stoppingToken);
                using var timer = new PeriodicTimer(Interval);
                do
                {
                    try
                    {
                        using var scope = scopeFactory.CreateScope();
                        var demo = scope.ServiceProvider.GetRequiredService<DemoAccountService>();
                        if (await demo.IsResetDueAsync())
                        {
                            await demo.ResetAsync("Automatisch zurückgesetzt", stoppingToken);
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // Ein Fehler beim Demo-Konto darf nie den Rest der API stören.
                        logger.LogError(ex, "Demo-Konto konnte nicht zurückgesetzt werden.");
                    }
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException)
            {
                // Herunterfahren.
            }
        }
    }
}
