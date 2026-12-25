using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using OnBazr.Application.Abstractions;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Infrastructure.Persistence;

public class OnBazrDbContext(DbContextOptions<OnBazrDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<User> Users => Set<User>();
    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Business> Businesses => Set<Business>();
    public DbSet<BusinessMember> BusinessMembers => Set<BusinessMember>();
    public DbSet<BusinessRequest> BusinessRequests => Set<BusinessRequest>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<CallLog> CallLogs => Set<CallLog>();

    Task IUnitOfWork.SaveChangesAsync(CancellationToken ct) => SaveChangesAsync(ct);

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<User>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.DisplayName).HasMaxLength(120);
            e.Property(x => x.PasswordHash).HasMaxLength(200);
            e.Property(x => x.SelfRegistered).HasDefaultValue(false);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20);
        });

        m.Entity<EmailOtp>(e =>
        {
            e.HasIndex(x => new { x.Email, x.ExpiresAt });
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.CodeHash).HasMaxLength(128);
        });

        m.Entity<Category>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Slug).HasMaxLength(60);
            e.Property(x => x.Name).HasMaxLength(120);
        });

        m.Entity<Business>(e =>
        {
            e.HasIndex(x => x.Subdomain).IsUnique();
            e.HasIndex(x => x.CustomDomain).IsUnique().HasFilter("[CustomDomain] IS NOT NULL");
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.Subdomain).HasMaxLength(30);
            e.Property(x => x.Area).HasMaxLength(120);
            e.Property(x => x.Tagline).HasMaxLength(200);
            e.Property(x => x.CustomDomain).HasMaxLength(253);
            e.Property(x => x.ExternalUrl).HasMaxLength(500);
            e.Property(x => x.TemplateId).HasMaxLength(60);
            e.Property(x => x.PriceFrom).HasPrecision(12, 2);
            e.Property(x => x.PriceTo).HasPrecision(12, 2);
            e.Property(x => x.SiteSource).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.HostingMode).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<BusinessRequest>(e =>
        {
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasIndex(x => x.RequesterUserId);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.Subdomain).HasMaxLength(30);
            e.Property(x => x.Area).HasMaxLength(120);
            e.Property(x => x.Tagline).HasMaxLength(200);
            e.Property(x => x.ExternalUrl).HasMaxLength(500);
            e.Property(x => x.Message).HasMaxLength(500);
            e.Property(x => x.ReviewNote).HasMaxLength(500);
            e.Property(x => x.HostingMode).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.RequesterUserId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Payment>(e =>
        {
            e.HasIndex(x => x.ProviderOrderId).IsUnique();
            e.HasIndex(x => x.BusinessId);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Provider).HasMaxLength(20);
            e.Property(x => x.ProviderOrderId).HasMaxLength(60);
            e.Property(x => x.ProviderPaymentId).HasMaxLength(60);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            e.HasOne<Business>().WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.PaidByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Order>(e =>
        {
            e.HasIndex(x => x.BusinessId);
            e.Ignore(x => x.Lines);
            e.Ignore(x => x.Reference);
            e.Property(x => x.CustomerName).HasMaxLength(80);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.Note).HasMaxLength(300);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne<Business>().WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });

        m.Entity<CallLog>(e =>
        {
            e.HasIndex(x => x.BusinessId);
            e.Property(x => x.CalledBy).HasMaxLength(254);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Remark).HasMaxLength(1000);
            e.HasOne<Business>().WithMany().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        });

        m.Entity<Business>().HasMany(b => b.Members).WithOne().HasForeignKey(x => x.BusinessId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<BusinessMember>(e =>
        {
            e.HasKey(x => new { x.BusinessId, x.UserId });
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.UserId);
        });

        if (Database.IsSqlite()) ApplySqliteConversions(m);
    }

    // SQLite cannot sort or compare DateTimeOffset and decimal natively, so store them as numbers.
    private static void ApplySqliteConversions(ModelBuilder m)
    {
        foreach (var prop in m.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            var type = Nullable.GetUnderlyingType(prop.ClrType) ?? prop.ClrType;
            if (type == typeof(DateTimeOffset)) prop.SetValueConverter(new DateTimeOffsetToBinaryConverter());
            else if (type == typeof(decimal)) prop.SetValueConverter(new DecimalToDoubleConverter());
        }
    }

    private sealed class DecimalToDoubleConverter()
        : ValueConverter<decimal, double>(v => (double)v, v => (decimal)v);
}
