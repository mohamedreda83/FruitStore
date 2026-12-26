using FruitStore.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Address>      Addresses     => Set<Address>();
    public DbSet<Product>      Products      => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Order>        Orders        => Set<Order>();
    public DbSet<OrderItem>    OrderItems    => Set<OrderItem>();
    public DbSet<Coupon>       Coupons       => Set<Coupon>();
    public DbSet<CouponUsage>  CouponUsages  => Set<CouponUsage>();
    public DbSet<SiteSettings> SiteSettings  => Set<SiteSettings>();
    public DbSet<AdminNotification> AdminNotifications => Set<AdminNotification>();
    public DbSet<AdminDevice> AdminDevices => Set<AdminDevice>();
    public DbSet<IntegrationSettings> IntegrationSettings => Set<IntegrationSettings>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<GameSettings> GameSettings => Set<GameSettings>();
    public DbSet<GameAccess> GameAccess => Set<GameAccess>();
    public DbSet<GameRun> GameRuns => Set<GameRun>();
    public DbSet<GameChallenge> GameChallenges => Set<GameChallenge>();
    public DbSet<GameWinner> GameWinners => Set<GameWinner>();
    public DbSet<AppRelease> AppReleases => Set<AppRelease>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(e =>
        {
            e.Property(u => u.FirstName).HasMaxLength(100);
            e.Property(u => u.LastName).HasMaxLength(100);
        });

        builder.Entity<Address>(e =>
        {
            e.HasIndex(a => a.UserId);
            e.HasOne(a => a.User).WithMany(u => u.Addresses)
             .HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Product>(e =>
        {
            e.HasIndex(p => p.IsActive);
            e.HasIndex(p => p.Category);
            e.Property(p => p.Price).HasColumnType("decimal(18,2)");
            e.Property(p => p.OfferPrice).HasColumnType("decimal(18,2)");
        });

        builder.Entity<ProductImage>(e =>
        {
            e.HasOne(i => i.Product).WithMany(p => p.Images)
             .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Order>(e =>
        {
            e.HasIndex(o => o.UserId);
            e.HasIndex(o => o.Status);
            e.HasIndex(o => o.CreatedAt);

            // Address fields are optional (nullable)
            e.Property(o => o.ShippingStreet).IsRequired(false);
            e.Property(o => o.ShippingCity).IsRequired(false);
            e.Property(o => o.ShippingState).IsRequired(false);
            e.Property(o => o.ShippingZipCode).IsRequired(false);
            e.Property(o => o.ShippingCountry).IsRequired(false);

            // DeliveryType stored as int, defaults to 0 (Delivery)
            e.Property(o => o.DeliveryType).HasDefaultValue(DeliveryType.Delivery);

            e.HasOne(o => o.User).WithMany(u => u.Orders)
             .HasForeignKey(o => o.UserId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(o => o.Coupon).WithMany()
             .HasForeignKey(o => o.CouponId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<OrderItem>(e =>
        {
            e.HasOne(i => i.Order).WithMany(o => o.Items)
             .HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Product).WithMany(p => p.OrderItems)
             .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Coupon>(e =>
        {
            e.HasIndex(c => c.Code).IsUnique();
        });

        builder.Entity<CouponUsage>(e =>
        {
            e.HasIndex(cu => new { cu.CouponId, cu.UserId }).IsUnique();
            e.HasOne(cu => cu.Coupon).WithMany(c => c.Usages)
             .HasForeignKey(cu => cu.CouponId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(cu => cu.User).WithMany(u => u.CouponUsages)
             .HasForeignKey(cu => cu.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SupportMessage>(e =>
        {
            e.HasIndex(m => m.UserId);
            e.HasIndex(m => new { m.Status, m.CreatedAt });
        });

        builder.Entity<GameAccess>().HasOne(a => a.User).WithOne().HasForeignKey<GameAccess>(a => a.UserId).OnDelete(DeleteBehavior.Cascade);

        builder.Entity<GameRun>(e =>
        {
            e.Property(r => r.Week).HasColumnType("date");
            e.HasIndex(r => new { r.Mode, r.ChallengeId, r.Week, r.Score });
            e.HasIndex(r => new { r.UserId, r.ChallengeId });
            e.HasIndex(r => new { r.Hash, r.ChallengeId }).IsUnique().HasFilter(null);
            e.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Challenge).WithMany(c => c.Runs).HasForeignKey(r => r.ChallengeId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<GameChallenge>(e =>
        {
            e.HasIndex(c => c.Code).IsUnique();
            e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GameWinner>(e =>
        {
            e.Property(w => w.Week).HasColumnType("date");
            e.HasIndex(w => new { w.Week, w.Rank }).IsUnique();
            e.HasOne(w => w.User).WithMany().HasForeignKey(w => w.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AdminNotification>(e =>
        {
            e.Property(n => n.Title).IsRequired().HasMaxLength(200);
            e.Property(n => n.Message).IsRequired().HasMaxLength(1000);
            e.Property(n => n.Url).HasMaxLength(300);
            e.HasIndex(n => n.CreatedAt);
            e.HasIndex(n => n.IsRead);
        });
    }
}
