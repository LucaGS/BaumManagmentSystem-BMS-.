using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Entities.Admin;
using Microsoft.EntityFrameworkCore;
using DotNet8.WebApi.Extensions;

namespace DotNet8.WebApi.Services.Admin
{
    /// <summary>Schreibt Admin-Aktionen ins Protokoll.</summary>
    public class AdminAuditService(AppDbContext context, IHttpContextAccessor httpContextAccessor)
    {
        public async Task LogAsync(string action, string target = "", string details = "", bool success = true)
        {
            var user = httpContextAccessor.HttpContext?.User;
            context.AdminAuditLogs.Add(new AdminAuditLog
            {
                AdminUserId = user.GetUserId(),
                AdminUsername = user?.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value
                    ?? user?.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.UniqueName)?.Value
                    ?? string.Empty,
                Action = action,
                Target = Truncate(target, 200),
                Details = Truncate(details, 2000),
                IpAddress = ClientIp(httpContextAccessor.HttpContext),
                Success = success,
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        public static string ClientIp(HttpContext? httpContext)
        {
            if (httpContext == null) return string.Empty;
            var forwarded = httpContext.Request.Headers["X-Forwarded-For"].ToString();
            return !string.IsNullOrWhiteSpace(forwarded)
                ? forwarded.Split(',')[0].Trim()
                : httpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        }

        private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
    }

    /// <summary>Speichert jeden KI-Aufruf für Nutzungsstatistik und Kostenabschätzung.</summary>
    public class AiUsageRecorder(AppDbContext context, ILogger<AiUsageRecorder> logger)
    {
        public async Task RecordAsync(int userId, string kind, int statusCode, int imageCount, int transcriptLength, TimeSpan duration)
        {
            try
            {
                context.AiUsageEvents.Add(new AiUsageEvent
                {
                    UserId = userId,
                    Kind = kind,
                    StatusCode = statusCode,
                    Success = statusCode is >= 200 and < 300,
                    ImageCount = imageCount,
                    TranscriptLength = transcriptLength,
                    DurationMs = (int)Math.Min(int.MaxValue, duration.TotalMilliseconds),
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Statistik darf die KI-Antwort nie verhindern.
                logger.LogWarning(ex, "KI-Nutzung konnte nicht gespeichert werden.");
            }
        }
    }

    /// <summary>Schlüssel/Wert-Einstellungen mit Standardwerten.</summary>
    public class SystemSettingsService(AppDbContext context)
    {
        public const string AiCostPerRequestCents = "ai.costPerRequestCents";
        public const string InvoicePrefix = "invoice.prefix";
        public const string DefaultTaxRatePercent = "invoice.taxRatePercent";
        public const string TrialDays = "billing.trialDays";
        public const string SelfSignupEnabled = "auth.selfSignupEnabled";
        public const string DemoEnabled = "demo.enabled";
        public const string DemoResetHours = "demo.resetHours";
        public const string DemoMaxAiRequestsPerDay = "demo.maxAiRequestsPerDay";

        /// <summary>Schalter, die nur 0 (aus) oder 1 (an) sein dürfen.</summary>
        public static readonly IReadOnlySet<string> SwitchKeys = new HashSet<string> { SelfSignupEnabled, DemoEnabled };

        public static readonly IReadOnlyDictionary<string, (string Default, string Description)> Known =
            new Dictionary<string, (string, string)>
            {
                [AiCostPerRequestCents] = ("0.3", "Geschätzte Kosten je KI-Auswertung in Cent (Gemini Flash, inkl. Fotos)"),
                [InvoicePrefix] = ("BMS", "Präfix der Rechnungsnummern"),
                [DefaultTaxRatePercent] = ("19", "Umsatzsteuer in Prozent für neue Rechnungen"),
                [TrialDays] = ("14", "Länge der Testphase in Tagen für neue Abos"),
                [SelfSignupEnabled] = ("0", "Selbst registrieren in der App erlauben (1 = an, 0 = aus). Aus: Interessenten fragen ein Konto an"),
                [DemoEnabled] = ("1", "Demo-Zugang auf der Startseite und beim Login anbieten (1 = an, 0 = aus)"),
                [DemoResetHours] = ("24", "Demo-Daten alle so viele Stunden zurücksetzen"),
                [DemoMaxAiRequestsPerDay] = ("20", "Höchstens so viele KI-Auswertungen pro Tag im Demo-Konto (alle Besucher zusammen)")
            };

        public async Task<Dictionary<string, string>> GetAllAsync()
        {
            var stored = await context.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
            return Known.ToDictionary(k => k.Key, k => stored.TryGetValue(k.Key, out var v) ? v : k.Value.Default);
        }

        public async Task<decimal> GetDecimalAsync(string key)
        {
            var all = await GetAllAsync();
            return decimal.TryParse(all.GetValueOrDefault(key), NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
                ? value
                : decimal.Parse(Known[key].Default, CultureInfo.InvariantCulture);
        }

        public async Task<string> GetStringAsync(string key) => (await GetAllAsync()).GetValueOrDefault(key) ?? string.Empty;

        public async Task SetAsync(string key, string value)
        {
            var entity = await context.SystemSettings.FindAsync(key);
            if (entity == null)
            {
                context.SystemSettings.Add(new SystemSetting { Key = key, Value = value, UpdatedAt = DateTime.UtcNow });
            }
            else
            {
                entity.Value = value;
                entity.UpdatedAt = DateTime.UtcNow;
            }
            await context.SaveChangesAsync();
        }
    }

    public record EffectiveLimits(int? MaxTrees, int? MaxGreenAreas, int? MaxAiRequestsPerMonth, int? MaxStorageMb);

    /// <summary>Tarif, Abo und Grenzen eines Nutzers.</summary>
    public class PlanResolver(AppDbContext context)
    {
        public async Task<Plan?> DefaultPlanAsync() =>
            await context.Plans.AsNoTracking().OrderByDescending(p => p.IsDefault).ThenBy(p => p.SortOrder).FirstOrDefaultAsync();

        public static EffectiveLimits Limits(Plan? plan, UserSubscription? subscription) => new(
            subscription?.MaxTreesOverride ?? plan?.MaxTrees,
            subscription?.MaxGreenAreasOverride ?? plan?.MaxGreenAreas,
            subscription?.MaxAiRequestsPerMonthOverride ?? plan?.MaxAiRequestsPerMonth,
            subscription?.MaxStorageMbOverride ?? plan?.MaxStorageMb);

        /// <summary>Tarif-Schlüssel je Nutzer (Abo, sonst Standardtarif).</summary>
        public async Task<string> PlanKeyForUserAsync(int userId)
        {
            var planKey = await context.UserSubscriptions.AsNoTracking()
                .Where(s => s.UserId == userId && s.Status != SubscriptionStatus.Canceled)
                .Join(context.Plans, s => s.PlanId, p => p.Id, (s, p) => p.Key)
                .FirstOrDefaultAsync();
            return planKey ?? (await DefaultPlanAsync())?.Key ?? string.Empty;
        }

        /// <summary>Monatlicher Umsatz eines Abos in Cent (Jahrespreis anteilig, abzüglich Rabatt).</summary>
        public static int MonthlyRevenueCents(Plan plan, UserSubscription subscription)
        {
            if (subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.PastDue)) return 0;
            decimal monthly = subscription.BillingInterval == BillingInterval.Yearly
                ? plan.PriceYearlyCents / 12m
                : plan.PriceMonthlyCents;
            return (int)Math.Round(monthly * (100 - Math.Clamp(subscription.DiscountPercent, 0, 100)) / 100m);
        }
    }

    /// <summary>Wertet Feature-Schalter für einen Nutzer aus.</summary>
    public static class FeatureFlagEvaluator
    {
        public static bool IsEnabledFor(FeatureFlag flag, int userId, string planKey)
        {
            if (!flag.Enabled) return false;
            if (SplitList(flag.UserIds).Contains(userId.ToString(CultureInfo.InvariantCulture))) return true;
            var plans = SplitList(flag.PlanKeys);
            if (plans.Count > 0 && !plans.Contains(planKey)) return false;
            return Bucket(flag.Key, userId) < Math.Clamp(flag.RolloutPercent, 0, 100);
        }

        /// <summary>Stabiler Wert 0–99 je Feature und Nutzer, damit der Rollout nicht springt.</summary>
        public static int Bucket(string key, int userId)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{key}:{userId}"));
            return (int)(BitConverter.ToUInt32(hash, 0) % 100);
        }

        public static HashSet<string> SplitList(string value) =>
            value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Legt beim ersten Start die Standardtarife an.</summary>
    public static class AdminSeeder
    {
        public static async Task SeedAsync(AppDbContext db)
        {
            if (await db.Plans.AnyAsync()) return;

            db.Plans.AddRange(
                new Plan
                {
                    Key = "free", Name = "Free", SortOrder = 0, IsDefault = true,
                    Description = "Zum Ausprobieren und für kleine Bestände",
                    PriceMonthlyCents = 0, PriceYearlyCents = 0,
                    MaxTrees = 50, MaxGreenAreas = 3, MaxAiRequestsPerMonth = 20, MaxStorageMb = 250, MaxShareLinks = 1,
                    Features = "pdf-export"
                },
                new Plan
                {
                    Key = "pro", Name = "Pro", SortOrder = 1,
                    Description = "Für selbstständige Baumkontrolleure",
                    PriceMonthlyCents = 2900, PriceYearlyCents = 29000,
                    MaxTrees = 2000, MaxGreenAreas = null, MaxAiRequestsPerMonth = 300, MaxStorageMb = 5000, MaxShareLinks = null,
                    Features = "pdf-export,ai-suggestions,customer-links,reminder-mail"
                },
                new Plan
                {
                    Key = "business", Name = "Business", SortOrder = 2,
                    Description = "Für Büros mit großen Beständen",
                    PriceMonthlyCents = 7900, PriceYearlyCents = 79000,
                    MaxTrees = null, MaxGreenAreas = null, MaxAiRequestsPerMonth = 1500, MaxStorageMb = 25000, MaxShareLinks = null,
                    Features = "pdf-export,ai-suggestions,customer-links,reminder-mail,priority-support"
                });
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Prüft, ob der KI-Dienst antwortet.</summary>
    public class AiServiceHealthClient(HttpClient httpClient, IConfiguration configuration)
    {
        public async Task<(string Status, string Detail, int? LatencyMs)> CheckAsync(CancellationToken cancellationToken)
        {
            var baseUrl = (configuration[InspectionAiClient.UrlKey] ?? string.Empty).Trim().TrimEnd('/');
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
            {
                return ("not_configured", "AI_SERVICE_URL ist nicht gesetzt.", null);
            }
            var watch = Stopwatch.StartNew();
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/health");
                var token = configuration[InspectionAiClient.TokenKey];
                if (!string.IsNullOrWhiteSpace(token)) request.Headers.Add("X-Internal-Token", token);
                using var response = await httpClient.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return (response.IsSuccessStatusCode ? "ok" : "error",
                    body.Length > 300 ? body[..300] : body,
                    (int)watch.ElapsedMilliseconds);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return ("down", ex.GetType().Name, (int)watch.ElapsedMilliseconds);
            }
        }
    }
}
