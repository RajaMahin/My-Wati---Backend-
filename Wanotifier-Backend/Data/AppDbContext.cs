using Microsoft.EntityFrameworkCore;
using Wanotifier_Backend.Data.Entities;

namespace Wanotifier_Backend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<WhatsAppAccount> WhatsAppAccounts => Set<WhatsAppAccount>();
    public DbSet<PhoneNumber> PhoneNumbers => Set<PhoneNumber>();
    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();
    public DbSet<WebhookEvent> WebhookEvents => Set<WebhookEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Tenant>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
        });

        b.Entity<WhatsAppAccount>(e =>
        {
            e.HasIndex(x => x.WabaId).IsUnique();
            e.Property(x => x.WabaId).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);
            e.HasOne(x => x.Tenant).WithMany(t => t.WhatsAppAccounts)
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PhoneNumber>(e =>
        {
            e.HasIndex(x => x.PhoneNumberId).IsUnique();
            e.Property(x => x.PhoneNumberId).HasMaxLength(64).IsRequired();
            e.Property(x => x.DisplayPhoneNumber).HasMaxLength(32);
            e.Property(x => x.VerifiedName).HasMaxLength(200);
            e.Property(x => x.QualityRating).HasMaxLength(32);
            e.HasOne(x => x.WhatsAppAccount).WithMany(a => a.PhoneNumbers)
                .HasForeignKey(x => x.WhatsAppAccountId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MessageTemplate>(e =>
        {
            e.HasIndex(x => new { x.WhatsAppAccountId, x.Name, x.Language }).IsUnique();
            e.HasIndex(x => x.MetaTemplateId);
            e.Property(x => x.Name).HasMaxLength(512).IsRequired();
            e.Property(x => x.Language).HasMaxLength(16).IsRequired();
            e.Property(x => x.Category).HasMaxLength(32).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.MetaTemplateId).HasMaxLength(64);
            e.Property(x => x.QualityScore).HasMaxLength(32);
            e.HasOne(x => x.WhatsAppAccount).WithMany(a => a.Templates)
                .HasForeignKey(x => x.WhatsAppAccountId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<WebhookEvent>(e =>
        {
            e.Property(x => x.WabaId).HasMaxLength(64);
            e.Property(x => x.Field).HasMaxLength(64);
            e.HasIndex(x => x.ReceivedAtUtc);
        });
    }
}
