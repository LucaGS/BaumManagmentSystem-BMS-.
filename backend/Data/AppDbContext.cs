using DotNet8.WebApi.Entities;
using DotNet8.WebApi.Entities.Admin;
using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Data
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<User> Users { get; set; }
        public DbSet<Tree> Trees { get; set; }
        public DbSet<Inspection> Inspections { get; set; }
        public DbSet<CrownInspection> CrownInspections { get; set; }
        public DbSet<TrunkInspection> TrunkInspections { get; set; }
        public DbSet<StemBaseInspection> StemBaseInspections { get; set; }
        public DbSet<GreenArea> GreenAreas { get; set; }
        public DbSet<Image> Images { get; set; }
        public DbSet<ArboriculturalMeasure> ArboriculturalMeasures { get; set; }
        public DbSet<GreenAreaShareLink> GreenAreaShareLinks { get; set; }
        public DbSet<AccountRequest> AccountRequests { get; set; }

        // Admin-Dashboard und Monetarisierung
        public DbSet<Plan> Plans { get; set; }
        public DbSet<UserSubscription> UserSubscriptions { get; set; }
        public DbSet<Invoice> Invoices { get; set; }
        public DbSet<FeatureFlag> FeatureFlags { get; set; }
        public DbSet<Announcement> Announcements { get; set; }
        public DbSet<AiUsageEvent> AiUsageEvents { get; set; }
        public DbSet<AdminAuditLog> AdminAuditLogs { get; set; }
        public DbSet<SystemSetting> SystemSettings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            // Bestehende Konten bekommen bei der Migration die Rolle "User".
            modelBuilder.Entity<User>().Property(u => u.Role).HasMaxLength(20).HasDefaultValue("User");
        }

    }
}
