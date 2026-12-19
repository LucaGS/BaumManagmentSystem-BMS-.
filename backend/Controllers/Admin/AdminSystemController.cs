using System.Diagnostics;
using System.Globalization;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Services;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Controllers.Admin
{
    /// <summary>Systemstatus, Protokoll und Einstellungen.</summary>
    [ApiController]
    [Route("api/Admin/System")]
    [Authorize(Policy = AdminPolicy.Name)]
    public class AdminSystemController(
        AppDbContext db,
        AiServiceHealthClient aiHealth,
        SystemSettingsService settings,
        AdminAuditService audit,
        IConfiguration configuration,
        IWebHostEnvironment environment) : ControllerBase
    {
        private static readonly DateTime StartedAt = Process.GetCurrentProcess().StartTime.ToUniversalTime();

        [HttpGet("Status")]
        public async Task<IActionResult> Status(CancellationToken ct)
        {
            var watch = Stopwatch.StartNew();
            string dbStatus;
            long? dbSize = null;
            int? dbLatency = null;
            var pendingMigrations = new List<string>();
            try
            {
                await db.Users.AsNoTracking().AnyAsync(ct);
                dbLatency = (int)watch.ElapsedMilliseconds;
                dbStatus = "ok";
                if (db.Database.IsNpgsql())
                {
                    dbSize = await db.Database
                        .SqlQueryRaw<long>("SELECT pg_database_size(current_database()) AS \"Value\"")
                        .SingleAsync(ct);
                }
                if (db.Database.IsRelational())
                {
                    pendingMigrations = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
                }
            }
            catch (Exception ex)
            {
                dbStatus = "down: " + ex.GetType().Name;
            }

            var (aiStatus, aiDetail, aiLatency) = await aiHealth.CheckAsync(ct);

            var checks = new List<object>
            {
                Check("Bootstrap-Variable entfernt", string.IsNullOrWhiteSpace(configuration[AdminBootstrap.EnvVar]),
                    string.IsNullOrWhiteSpace(configuration[AdminBootstrap.EnvVar])
                        ? $"{AdminBootstrap.EnvVar} ist nicht gesetzt"
                        : $"{AdminBootstrap.EnvVar} ist noch gesetzt. Nach dem ersten Admin bitte entfernen", warnOnly: true),
                Check("Admins", await db.Users.CountAsync(u => u.Role == Roles.Admin, ct) is var admins && admins > 0,
                    $"{admins} Admin-Konto/Konten", warnOnly: true),
                Check("JWT-Schlüssel", !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(JwtSigningKey.EnvVar)),
                    "AppSettings__Token " + (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(JwtSigningKey.EnvVar)) ? "fehlt (Rückfall auf JWT_SECRET_KEY oder Zufallsschlüssel)" : "ist gesetzt")),
                Check("Alter JWT-Name entfernt", string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(JwtSigningKey.LegacyEnvVar)),
                    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(JwtSigningKey.LegacyEnvVar)) ? "JWT_SECRET_KEY ist nicht mehr gesetzt" : "JWT_SECRET_KEY ist noch gesetzt und kann nach der Rotation weg", warnOnly: true),
                Check("KI-Dienst eingerichtet", !string.IsNullOrWhiteSpace(configuration[InspectionAiClient.UrlKey]), "AI_SERVICE_URL"),
                Check("KI-Token", !string.IsNullOrWhiteSpace(configuration[InspectionAiClient.TokenKey]), "AI_SERVICE_TOKEN", warnOnly: true),
                Check("Zusätzliche CORS-Domains", !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS")),
                    Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS") ?? "CORS_ALLOWED_ORIGINS ist nicht gesetzt. Die Admin-Domain muss dort ergänzt werden", warnOnly: true)
            };

            var counts = new
            {
                users = await db.Users.CountAsync(ct),
                greenAreas = await db.GreenAreas.CountAsync(ct),
                trees = await db.Trees.CountAsync(ct),
                inspections = await db.Inspections.CountAsync(ct),
                images = await db.Images.CountAsync(ct),
                shareLinks = await db.GreenAreaShareLinks.CountAsync(ct),
                aiUsageEvents = await db.AiUsageEvents.CountAsync(ct),
                invoices = await db.Invoices.CountAsync(ct)
            };

            var process = Process.GetCurrentProcess();
            return Ok(new
            {
                checkedAt = DateTime.UtcNow,
                database = new
                {
                    status = dbStatus,
                    provider = db.Database.ProviderName,
                    latencyMs = dbLatency,
                    sizeBytes = dbSize,
                    volumeBytes = 5L * 1024 * 1024 * 1024,
                    pendingMigrations
                },
                aiService = new { status = aiStatus, detail = aiDetail, latencyMs = aiLatency },
                runtime = new
                {
                    environment = environment.EnvironmentName,
                    railwayEnvironment = Environment.GetEnvironmentVariable("RAILWAY_ENVIRONMENT_NAME") ?? string.Empty,
                    commit = Environment.GetEnvironmentVariable("RAILWAY_GIT_COMMIT_SHA") ?? string.Empty,
                    commitMessage = Environment.GetEnvironmentVariable("RAILWAY_GIT_COMMIT_MESSAGE") ?? string.Empty,
                    deploymentId = Environment.GetEnvironmentVariable("RAILWAY_DEPLOYMENT_ID") ?? string.Empty,
                    startedAt = StartedAt,
                    uptimeSeconds = (long)(DateTime.UtcNow - StartedAt).TotalSeconds,
                    dotnet = Environment.Version.ToString(),
                    memoryMb = Math.Round(process.WorkingSet64 / 1024d / 1024d, 1)
                },
                checks,
                counts
            });
        }

        [HttpGet("Settings")]
        public async Task<IActionResult> GetSettings()
        {
            var values = await settings.GetAllAsync();
            return Ok(SystemSettingsService.Known.Select(k => new
            {
                key = k.Key,
                value = values[k.Key],
                defaultValue = k.Value.Default,
                description = k.Value.Description
            }));
        }

        [HttpPut("Settings")]
        public async Task<IActionResult> SaveSettings([FromBody] Dictionary<string, string> values)
        {
            foreach (var (key, raw) in values)
            {
                if (!SystemSettingsService.Known.ContainsKey(key)) return BadRequest(new { detail = $"Unbekannte Einstellung: {key}" });
                var value = (raw ?? string.Empty).Trim();
                if (key != SystemSettingsService.InvoicePrefix &&
                    (!decimal.TryParse(value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var number) || number < 0))
                {
                    return BadRequest(new { detail = $"{key}: bitte eine Zahl ab 0 angeben." });
                }
                if (SystemSettingsService.SwitchKeys.Contains(key) && value is not ("0" or "1"))
                {
                    return BadRequest(new { detail = $"{key}: bitte 1 (an) oder 0 (aus) angeben." });
                }
                if (key == SystemSettingsService.DemoResetHours && (!int.TryParse(value, out var hours) || hours < 1))
                {
                    return BadRequest(new { detail = "Demo zurücksetzen: bitte eine ganze Zahl ab 1 (Stunden) angeben." });
                }
                if (key == SystemSettingsService.InvoicePrefix && (value.Length is 0 or > 12 || !value.All(char.IsLetterOrDigit)))
                {
                    return BadRequest(new { detail = "Rechnungspräfix: 1 bis 12 Buchstaben oder Ziffern." });
                }
                await settings.SetAsync(key, key == SystemSettingsService.InvoicePrefix ? value : value.Replace(',', '.'));
            }
            await audit.LogAsync("settings.update", "settings", string.Join(", ", values.Select(v => $"{v.Key}={v.Value}")));
            return await GetSettings();
        }

        private static object Check(string name, bool ok, string detail, bool warnOnly = false) =>
            new { name, status = ok ? "ok" : warnOnly ? "warn" : "error", detail };
    }
}
