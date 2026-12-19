using System.Globalization;
using System.Text;
using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities.Admin;
using DotNet8.WebApi.Extensions;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Controllers.Admin
{
    public class SubscriptionRequest
    {
        public int PlanId { get; set; }
        public string Status { get; set; } = SubscriptionStatus.Active;
        public string BillingInterval { get; set; } = Entities.Admin.BillingInterval.Monthly;
        public DateTime? StartedAt { get; set; }
        public DateTime? TrialEndsAt { get; set; }
        public DateTime? CurrentPeriodEnd { get; set; }
        public int DiscountPercent { get; set; }
        public int? MaxTreesOverride { get; set; }
        public int? MaxGreenAreasOverride { get; set; }
        public int? MaxAiRequestsPerMonthOverride { get; set; }
        public int? MaxStorageMbOverride { get; set; }
        public string? Notes { get; set; }
    }

    public class SuspendRequest
    {
        public string? Reason { get; set; }
    }

    public class RoleRequest
    {
        public string Role { get; set; } = string.Empty;
    }

    /// <summary>Nutzerübersicht, Abo, Grenzen und Sperren.</summary>
    [ApiController]
    [Route("api/Admin/Users")]
    [Authorize(Policy = AdminPolicy.Name)]
    public class AdminUsersController(
        AppDbContext db,
        AdminUserQuery userQuery,
        AdminAuditService audit,
        UserAccessCache accessCache,
        SystemSettingsService settings) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? filter, CancellationToken ct)
        {
            IEnumerable<AdminUserRow> rows = await userQuery.LoadAsync(ct: ct);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                rows = rows.Where(r =>
                    r.Username.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.Email.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    r.Id.ToString(CultureInfo.InvariantCulture) == term);
            }
            rows = filter switch
            {
                "suspended" => rows.Where(r => r.IsSuspended),
                "admins" => rows.Where(r => r.Role == Roles.Admin),
                "demo" => rows.Where(r => r.IsDemo),
                "paying" => rows.Where(r => r.MonthlyRevenueCents > 0),
                "trialing" => rows.Where(r => r.SubscriptionStatus == SubscriptionStatus.Trialing),
                "over-limit" => rows.Where(r => r.OverLimit.Count > 0),
                "inactive" => rows.Where(r => r.LastActivityAt == null || r.LastActivityAt < DateTime.UtcNow.AddDays(-60)),
                _ => rows
            };
            return Ok(rows.OrderByDescending(r => r.LastActivityAt ?? DateTime.MinValue).ThenBy(r => r.Id));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id, CancellationToken ct)
        {
            var row = (await userQuery.LoadAsync(id, ct)).FirstOrDefault();
            if (row == null) return NotFound();

            var subscription = await db.UserSubscriptions.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == id, ct);
            var invoices = await db.Invoices.AsNoTracking().Where(i => i.UserId == id)
                .OrderByDescending(i => i.IssuedAt).Take(50).ToListAsync(ct);

            var since = DateTime.UtcNow.Date.AddMonths(-11);
            var monthStart = new DateTime(since.Year, since.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var inspectionDates = await db.Inspections.AsNoTracking()
                .Where(i => i.UserId == id && i.PerformedAt >= monthStart).Select(i => i.PerformedAt).ToListAsync(ct);
            var aiDates = await db.AiUsageEvents.AsNoTracking()
                .Where(e => e.UserId == id && e.CreatedAt >= monthStart).Select(e => e.CreatedAt).ToListAsync(ct);
            var monthly = Enumerable.Range(0, 12).Select(offset =>
            {
                var m = monthStart.AddMonths(offset);
                return new
                {
                    month = m.ToString("yyyy-MM"),
                    inspections = inspectionDates.Count(d => d.Year == m.Year && d.Month == m.Month),
                    aiRequests = aiDates.Count(d => d.Year == m.Year && d.Month == m.Month)
                };
            }).ToList();

            return Ok(new { user = row, subscription, invoices, monthly });
        }

        [HttpPut("{id:int}/Subscription")]
        public async Task<IActionResult> SetSubscription(int id, [FromBody] SubscriptionRequest request, CancellationToken ct)
        {
            if (!await db.Users.AnyAsync(u => u.Id == id, ct)) return NotFound();
            var plan = await db.Plans.FirstOrDefaultAsync(p => p.Id == request.PlanId, ct);
            if (plan == null) return BadRequest(new { detail = "Tarif nicht gefunden." });
            if (!SubscriptionStatus.All.Contains(request.Status)) return BadRequest(new { detail = "Unbekannter Abo-Status." });
            if (!BillingInterval.All.Contains(request.BillingInterval)) return BadRequest(new { detail = "Unbekanntes Abrechnungsintervall." });
            if (request.DiscountPercent is < 0 or > 100) return BadRequest(new { detail = "Rabatt muss zwischen 0 und 100 % liegen." });
            if (new[] { request.MaxTreesOverride, request.MaxGreenAreasOverride, request.MaxAiRequestsPerMonthOverride, request.MaxStorageMbOverride }
                .Any(v => v is < 0))
            {
                return BadRequest(new { detail = "Grenzen dürfen nicht negativ sein." });
            }

            var subscription = await db.UserSubscriptions.FirstOrDefaultAsync(s => s.UserId == id, ct);
            var isNew = subscription == null;
            if (subscription == null)
            {
                subscription = new UserSubscription { UserId = id, StartedAt = request.StartedAt ?? DateTime.UtcNow };
                db.UserSubscriptions.Add(subscription);
            }

            var trialDays = (int)await settings.GetDecimalAsync(SystemSettingsService.TrialDays);
            subscription.PlanId = plan.Id;
            if (subscription.Status != SubscriptionStatus.Canceled && request.Status == SubscriptionStatus.Canceled)
            {
                subscription.CanceledAt = DateTime.UtcNow;
            }
            else if (request.Status != SubscriptionStatus.Canceled)
            {
                subscription.CanceledAt = null;
            }
            subscription.Status = request.Status;
            subscription.BillingInterval = request.BillingInterval;
            if (request.StartedAt.HasValue) subscription.StartedAt = ToUtc(request.StartedAt.Value);
            subscription.TrialEndsAt = request.TrialEndsAt.HasValue
                ? ToUtc(request.TrialEndsAt.Value)
                : request.Status == SubscriptionStatus.Trialing && subscription.TrialEndsAt == null
                    ? DateTime.UtcNow.AddDays(trialDays)
                    : subscription.TrialEndsAt;
            subscription.CurrentPeriodEnd = request.CurrentPeriodEnd.HasValue ? ToUtc(request.CurrentPeriodEnd.Value) : subscription.CurrentPeriodEnd;
            subscription.DiscountPercent = request.DiscountPercent;
            subscription.MaxTreesOverride = request.MaxTreesOverride;
            subscription.MaxGreenAreasOverride = request.MaxGreenAreasOverride;
            subscription.MaxAiRequestsPerMonthOverride = request.MaxAiRequestsPerMonthOverride;
            subscription.MaxStorageMbOverride = request.MaxStorageMbOverride;
            subscription.Notes = (request.Notes ?? string.Empty).Trim();
            subscription.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            await audit.LogAsync(isNew ? "subscription.create" : "subscription.update", $"user:{id}",
                $"{plan.Key}, {subscription.Status}, {subscription.BillingInterval}, Rabatt {subscription.DiscountPercent} %");
            return Ok(subscription);
        }

        [HttpDelete("{id:int}/Subscription")]
        public async Task<IActionResult> DeleteSubscription(int id, CancellationToken ct)
        {
            var subscription = await db.UserSubscriptions.FirstOrDefaultAsync(s => s.UserId == id, ct);
            if (subscription == null) return NotFound();
            db.UserSubscriptions.Remove(subscription);
            await db.SaveChangesAsync(ct);
            await audit.LogAsync("subscription.delete", $"user:{id}");
            return NoContent();
        }

        [HttpPost("{id:int}/Suspend")]
        public async Task<IActionResult> Suspend(int id, [FromBody] SuspendRequest request, CancellationToken ct)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user == null) return NotFound();
            if (IsSelf(id)) return Conflict(new { detail = "Du kannst dich nicht selbst sperren." });
            user.IsSuspended = true;
            user.SuspendedReason = (request.Reason ?? string.Empty).Trim();
            await db.SaveChangesAsync(ct);
            accessCache.Invalidate();
            await audit.LogAsync("user.suspend", $"user:{id}", user.SuspendedReason);
            return NoContent();
        }

        [HttpPost("{id:int}/Unsuspend")]
        public async Task<IActionResult> Unsuspend(int id, CancellationToken ct)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user == null) return NotFound();
            user.IsSuspended = false;
            user.SuspendedReason = string.Empty;
            await db.SaveChangesAsync(ct);
            accessCache.Invalidate();
            await audit.LogAsync("user.unsuspend", $"user:{id}");
            return NoContent();
        }

        /// <summary>Macht einen Nutzer zum Admin oder nimmt die Rolle wieder weg.</summary>
        [HttpPut("{id:int}/Role")]
        public async Task<IActionResult> SetRole(int id, [FromBody] RoleRequest request, CancellationToken ct)
        {
            if (!Roles.All.Contains(request.Role)) return BadRequest(new { detail = "Rolle muss User oder Admin sein." });
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user == null) return NotFound();
            if (user.IsDemo && request.Role == Roles.Admin)
            {
                return Conflict(new { detail = "Das Demo-Konto kann kein Admin werden." });
            }
            if (IsSelf(id) && request.Role != Roles.Admin)
            {
                return Conflict(new { detail = "Du kannst dir die Admin-Rolle nicht selbst entziehen." });
            }
            var previous = user.Role;
            user.Role = request.Role;
            await db.SaveChangesAsync(ct);
            accessCache.Invalidate();
            await audit.LogAsync("user.role", $"user:{id}", $"{user.Username}: {previous} → {request.Role}");
            return NoContent();
        }

        private bool IsSelf(int id) => User.TryGetUserId(out var me) && me == id;

        [HttpGet("Export")]
        public async Task<IActionResult> Export(CancellationToken ct)
        {
            var rows = await userQuery.LoadAsync(ct: ct);
            var csv = new StringBuilder();
            csv.AppendLine("Id;Benutzername;E-Mail;Registriert;Letzte Aktivität;Gesperrt;Tarif;Abo-Status;MRR (EUR);Grünflächen;Bäume;Kontrollen;Fotos;Speicher (MB);KI diesen Monat;Über Grenze");
            foreach (var r in rows.OrderBy(r => r.Id))
            {
                csv.AppendLine(string.Join(';',
                    r.Id, Csv(r.Username), Csv(r.Email),
                    r.CreatedAt?.ToString("yyyy-MM-dd") ?? "", r.LastActivityAt?.ToString("yyyy-MM-dd") ?? "",
                    r.IsSuspended ? "ja" : "nein", Csv(r.PlanName), r.SubscriptionStatus,
                    (r.MonthlyRevenueCents / 100m).ToString("0.00", CultureInfo.GetCultureInfo("de-DE")),
                    r.GreenAreas, r.Trees, r.Inspections, r.Images,
                    (r.StorageBytes / 1024m / 1024m).ToString("0.0", CultureInfo.GetCultureInfo("de-DE")),
                    r.AiRequestsThisMonth, string.Join(",", r.OverLimit)));
            }
            await audit.LogAsync("users.export", "users", $"{rows.Count} Nutzer");
            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),
                "text/csv; charset=utf-8", $"bms-nutzer-{DateTime.UtcNow:yyyy-MM-dd}.csv");
        }

        /// <summary>Schützt vor Formeln in Excel (CSV-Injection) und maskiert Semikolons.</summary>
        internal static string Csv(string value)
        {
            if (value.Length > 0 && "=+-@\t\r".Contains(value[0])) value = "'" + value;
            return value.Contains(';') || value.Contains('"') || value.Contains('\n')
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value;
        }

        internal static DateTime ToUtc(DateTime value) =>
            value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
    }
}
