using Microsoft.EntityFrameworkCore;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Infrastructure.Persistence;

public static class Seeder
{
    private static readonly (string Slug, string Name)[] Categories =
    [
        ("perfume", "Perfume and fragrance"),
        ("islamic-gifts", "Religious and gifts"),   // the slug keeps its old spelling so existing shops and links still work
        ("fashion", "Fashion and clothing"),
        ("food", "Food and restaurants"),
        ("services", "Services"),
        ("mobiles", "Mobiles"),
        ("electronics", "Electronics"),
        ("beauty", "Beauty"),
        ("home", "Home"),
        ("appliances", "Appliances"),
        ("toys", "Toys, baby and kids"),
        ("auto", "Auto accessories"),
        ("sports", "Sports and fitness"),
        ("furniture", "Furniture"),
        ("music", "Music"),
        ("two-wheelers", "2 Wheelers")
    ];

    /// <summary>Idempotent: adds missing categories and, when an email is given, the first admin.</summary>
    public static async Task SeedAsync(
        OnBazrDbContext db, string? adminEmail, CancellationToken ct = default,
        string? adminPassword = null, OnBazr.Application.Abstractions.IPasswordHasher? hasher = null)
    {
        foreach (var (slug, name) in Categories)
        {
            var existing = await db.Categories.FirstOrDefaultAsync(c => c.Slug == slug, ct);
            if (existing is null) db.Categories.Add(Category.Create(slug, name));
            else if (existing.Name != name) existing.Rename(name);   // keeps names in step when the list above changes
        }

        if (!string.IsNullOrWhiteSpace(adminEmail) &&
            !await db.Users.AnyAsync(u => u.Email == User.NormalizeEmail(adminEmail), ct))
            db.Users.Add(User.Create(adminEmail, "Admin", UserRole.Admin, DateTimeOffset.UtcNow));

        await db.SaveChangesAsync(ct);

        // The first admin needs a password to sign in. It is set only while none exists, so a changed password is never overwritten.
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrEmpty(adminPassword) && hasher is not null)
        {
            var admin = await db.Users.FirstOrDefaultAsync(u => u.Email == User.NormalizeEmail(adminEmail), ct);
            if (admin is not null && admin.PasswordHash is null && OnBazr.Application.Auth.PasswordRules.Check(adminPassword) is null)
            {
                admin.SetPasswordHash(hasher.Hash(adminPassword));
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
