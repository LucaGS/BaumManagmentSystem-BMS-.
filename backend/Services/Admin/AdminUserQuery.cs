using DotNet8.WebApi.Data;
using DotNet8.WebApi.Entities.Admin;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Services.Admin
{
    public record AdminUserRow(
        int Id,
        string Username,
        string Email,
        string Role,
        DateTime? CreatedAt,
        DateTime? LastLoginAt,
        DateTime? LastActivityAt,
        bool IsSuspended,
        string SuspendedReason,
        int? PlanId,
        string PlanKey,
        string PlanName,
        bool HasSubscription,
        string SubscriptionStatus,
        string BillingInterval,
        int MonthlyRevenueCents,
        int GreenAreas,
        int Trees,
        int Inspections,
        int Images,
        long StorageBytes,
        int ActiveShareLinks,
        int AiRequestsThisMonth,
        EffectiveLimits Limits,
        IReadOnlyList<string> OverLimit,
        bool IsDemo);

    /// <summary>Sammelt Nutzung, Tarif und Grenzen aller Nutzer mit wenigen gruppierten Abfragen.</summary>
    public class AdminUserQuery(AppDbContext db, PlanResolver planResolver)
    {
        public async Task<List<AdminUserRow>> LoadAsync(int? onlyUserId = null, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var usersQuery = db.Users.AsNoTracking();
            if (onlyUserId is int id) usersQuery = usersQuery.Where(u => u.Id == id);
            var users = await usersQuery
                .Select(u => new { u.Id, u.Username, u.Email, u.Role, u.CreatedAt, u.LastLoginAt, u.IsSuspended, u.SuspendedReason, u.IsDemo })
                .ToListAsync(ct);

            var areas = await db.GreenAreas.AsNoTracking().GroupBy(g => g.UserId)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
            var trees = await db.Trees.AsNoTracking().GroupBy(t => t.UserId)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
            var inspections = await db.Inspections.AsNoTracking().GroupBy(i => i.UserId)
                .Select(g => new { g.Key, Count = g.Count(), Last = g.Max(i => i.PerformedAt) })
                .ToDictionaryAsync(x => x.Key, x => (x.Count, x.Last), ct);
            var images = await (from img in db.Images.AsNoTracking()
                                join t in db.Trees.AsNoTracking() on img.TreeId equals t.Id
                                group img.Data.Length by t.UserId into g
                                select new { g.Key, Count = g.Count(), Bytes = g.Sum(len => (long)len) })
                .ToDictionaryAsync(x => x.Key, x => (x.Count, x.Bytes), ct);
            var links = await db.GreenAreaShareLinks.AsNoTracking()
                .Where(l => l.RevokedAt == null && (l.ExpiresAt == null || l.ExpiresAt > now))
                .GroupBy(l => l.UserId)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
            var ai = await db.AiUsageEvents.AsNoTracking().Where(e => e.CreatedAt >= monthStart)
                .GroupBy(e => e.UserId)
                .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);

            var plans = await db.Plans.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
            var subscriptions = await db.UserSubscriptions.AsNoTracking().ToDictionaryAsync(s => s.UserId, ct);
            var defaultPlan = await planResolver.DefaultPlanAsync();

            return users.Select(u =>
            {
                subscriptions.TryGetValue(u.Id, out var sub);
                Plan? plan = sub != null && plans.TryGetValue(sub.PlanId, out var p) ? p : defaultPlan;
                var limits = PlanResolver.Limits(plan, sub);
                var treeCount = trees.GetValueOrDefault(u.Id);
                var areaCount = areas.GetValueOrDefault(u.Id);
                var (inspectionCount, lastInspection) = inspections.TryGetValue(u.Id, out var ins) ? ins : (0, (DateTime?)null);
                var (imageCount, bytes) = images.TryGetValue(u.Id, out var im) ? im : (0, 0L);
                var aiCount = ai.GetValueOrDefault(u.Id);

                var over = new List<string>();
                if (limits.MaxTrees is int mt && treeCount > mt) over.Add("trees");
                if (limits.MaxGreenAreas is int mg && areaCount > mg) over.Add("greenAreas");
                if (limits.MaxAiRequestsPerMonth is int ma && aiCount > ma) over.Add("aiRequests");
                if (limits.MaxStorageMb is int ms && bytes > ms * 1024L * 1024L) over.Add("storage");

                var lastActivity = new[] { u.LastLoginAt, lastInspection }.Where(d => d.HasValue).Max();

                return new AdminUserRow(
                    u.Id, u.Username, u.Email, u.Role, u.CreatedAt, u.LastLoginAt, lastActivity,
                    u.IsSuspended, u.SuspendedReason,
                    plan?.Id, plan?.Key ?? string.Empty, plan?.Name ?? "–",
                    sub != null,
                    sub?.Status ?? "none",
                    sub?.BillingInterval ?? string.Empty,
                    sub != null && plan != null ? PlanResolver.MonthlyRevenueCents(plan, sub) : 0,
                    areaCount, treeCount, inspectionCount, imageCount, bytes,
                    links.GetValueOrDefault(u.Id), aiCount, limits, over, u.IsDemo);
            }).ToList();
        }
    }
}
