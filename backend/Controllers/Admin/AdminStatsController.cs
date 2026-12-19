using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities.Admin;
using DotNet8.WebApi.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Controllers.Admin
{
    /// <summary>Kennzahlen und Verlauf für die Startseite des Dashboards.</summary>
    [ApiController]
    [Route("api/Admin/Stats")]
    [Authorize(Policy = AdminPolicy.Name)]
    public class AdminStatsController(AppDbContext db, AdminUserQuery userQuery, SystemSettingsService settings) : ControllerBase
    {
        /// <summary>Nie kontrollierte Bäume haben DateTime.MinValue als nächste Kontrolle.</summary>
        private static readonly DateTime NeverInspected = new(1, 1, 2, 0, 0, 0, DateTimeKind.Utc);

        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var since30 = now.AddDays(-30);
            // Das Demo-Konto zählt nicht als Kunde: Kennzahlen ohne seine Daten.
            var allRows = await userQuery.LoadAsync(ct: ct);
            var demoIds = allRows.Where(r => r.IsDemo).Select(r => r.Id).ToList();
            var rows = allRows.Where(r => !r.IsDemo).ToList();

            var inspections30 = await db.Inspections.AsNoTracking().Where(i => i.PerformedAt >= since30 && !demoIds.Contains(i.UserId))
                .Select(i => i.UserId).ToListAsync(ct);
            var activeUsers30 = rows.Count(r => r.LastActivityAt >= since30);
            var ai30 = await db.AiUsageEvents.AsNoTracking().CountAsync(e => e.CreatedAt >= since30, ct);
            var costPerRequest = await settings.GetDecimalAsync(SystemSettingsService.AiCostPerRequestCents);
            var overdueTrees = await db.Trees.AsNoTracking()
                .CountAsync(t => t.NextInspection > NeverInspected && t.NextInspection < now && !demoIds.Contains(t.UserId), ct);
            var openAccountRequests = await db.AccountRequests.AsNoTracking()
                .CountAsync(r => r.Status == Entities.AccountRequestStatus.Open, ct);
            var openInvoices = await db.Invoices.AsNoTracking()
                .Where(i => i.Status == InvoiceStatus.Open).SumAsync(i => (long?)i.AmountCents, ct) ?? 0;

            var mrr = rows.Sum(r => r.MonthlyRevenueCents);
            var planDistribution = rows.GroupBy(r => r.PlanName)
                .Select(g => new { plan = g.Key, users = g.Count(), mrrCents = g.Sum(r => r.MonthlyRevenueCents) })
                .OrderByDescending(x => x.users).ToList();

            return Ok(new
            {
                users = new
                {
                    total = rows.Count,
                    new30Days = rows.Count(r => r.CreatedAt >= since30),
                    active30Days = activeUsers30,
                    suspended = rows.Count(r => r.IsSuspended),
                    paying = rows.Count(r => r.MonthlyRevenueCents > 0),
                    trialing = rows.Count(r => r.SubscriptionStatus == SubscriptionStatus.Trialing),
                    overLimit = rows.Count(r => r.OverLimit.Count > 0),
                    openAccountRequests
                },
                revenue = new
                {
                    mrrCents = mrr,
                    arrCents = mrr * 12L,
                    openInvoicesCents = openInvoices,
                    arpuCents = rows.Count(r => r.MonthlyRevenueCents > 0) is var paying and > 0 ? mrr / paying : 0
                },
                content = new
                {
                    greenAreas = rows.Sum(r => r.GreenAreas),
                    trees = rows.Sum(r => r.Trees),
                    inspections = rows.Sum(r => r.Inspections),
                    inspections30Days = inspections30.Count,
                    images = rows.Sum(r => r.Images),
                    storageBytes = rows.Sum(r => r.StorageBytes),
                    activeShareLinks = rows.Sum(r => r.ActiveShareLinks),
                    overdueTrees
                },
                ai = new
                {
                    requests30Days = ai30,
                    estimatedCost30DaysCents = Math.Round(ai30 * costPerRequest, 2)
                },
                planDistribution
            });
        }

        /// <summary>Tageswerte der letzten Tage: Kontrollen, neue Nutzer, KI-Aufrufe, aktive Nutzer.</summary>
        [HttpGet("Activity")]
        public async Task<IActionResult> Activity([FromQuery] int days = 90, CancellationToken ct = default)
        {
            days = Math.Clamp(days, 7, 365);
            var start = DateTime.UtcNow.Date.AddDays(-(days - 1));

            var inspections = await db.Inspections.AsNoTracking().Where(i => i.PerformedAt >= start)
                .Select(i => new { i.PerformedAt, i.UserId }).ToListAsync(ct);
            var newUsers = await db.Users.AsNoTracking().Where(u => u.CreatedAt >= start)
                .Select(u => u.CreatedAt!.Value).ToListAsync(ct);
            var ai = await db.AiUsageEvents.AsNoTracking().Where(e => e.CreatedAt >= start)
                .Select(e => new { e.CreatedAt, e.Success }).ToListAsync(ct);

            var series = Enumerable.Range(0, days).Select(offset =>
            {
                var day = start.AddDays(offset);
                var dayInspections = inspections.Where(i => i.PerformedAt.Date == day).ToList();
                return new
                {
                    date = day.ToString("yyyy-MM-dd"),
                    inspections = dayInspections.Count,
                    activeUsers = dayInspections.Select(i => i.UserId).Distinct().Count(),
                    newUsers = newUsers.Count(d => d.Date == day),
                    aiRequests = ai.Count(e => e.CreatedAt.Date == day),
                    aiFailures = ai.Count(e => e.CreatedAt.Date == day && !e.Success)
                };
            }).ToList();

            return Ok(series);
        }
    }
}
