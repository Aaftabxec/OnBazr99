using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Sites;
using OnBazr.Domain.Businesses;

namespace OnBazr.Infrastructure.Persistence;

/// <summary>
/// Idempotent: for each folder under the seed root that has a <c>listing.json</c>, registers the shop
/// (name, category, area, tagline, search keywords), stores its static files like an uploaded site and
/// keeps the listing live. Runs on startup, so editing a site or its listing and redeploying updates it.
/// </summary>
public static class SiteSeeder
{
    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase) { "tools", "scripts", "node_modules", ".git" };
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private sealed record Listing(string Name, string Category, string Area, string Tagline, List<string>? Keywords, List<string>? PaymentOptions);

    public static async Task SeedAsync(OnBazrDbContext db, ISiteStorage storage, IClock clock, string? seedRoot, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(seedRoot) || !Directory.Exists(seedRoot)) return;

        // Sample shops are created only in a brand-new database. Afterwards an admin may remove one for good,
        // so a missing sample shop is not created again at the next start.
        var freshDatabase = !await db.Businesses.AnyAsync(ct);

        foreach (var dir in Directory.EnumerateDirectories(seedRoot))
        {
            var listingPath = Path.Combine(dir, "listing.json");
            if (!File.Exists(listingPath)) continue;

            var listing = JsonSerializer.Deserialize<Listing>(await File.ReadAllTextAsync(listingPath, ct), Json)
                ?? throw new InvalidOperationException($"Empty listing: {listingPath}");
            var subdomain = Path.GetFileName(dir).ToLowerInvariant();

            var category = await db.Categories.FirstOrDefaultAsync(c => c.Slug == listing.Category, ct)
                ?? throw new InvalidOperationException($"Unknown category '{listing.Category}' in {listingPath}");

            var now = clock.UtcNow;
            var business = await db.Businesses.FirstOrDefaultAsync(b => b.Subdomain == subdomain, ct);
            if (business is null && !freshDatabase) continue;
            if (business is null)
            {
                business = Business.Register(listing.Name, subdomain, category.Id, listing.Area, listing.Tagline,
                    listing.Keywords ?? [], SiteSource.Upload, HostingMode.Hosted, null, now);
                business.SetPaymentOptions(listing.PaymentOptions ?? []);
                business.RecordAnnualPayment(now);
                db.Businesses.Add(business);
            }
            else
            {
                business.UpdateListing(listing.Area, listing.Tagline);
                business.SetKeywords(listing.Keywords ?? []);
                business.SetPaymentOptions(listing.PaymentOptions ?? []);
                // A sample shop is only given its first year when it is created. When that year ends it needs a real
                // payment like any other shop; restarting the app must not renew it for free.
            }
            business.MarkSiteUploaded(now);

            await storage.ReplaceAsync(subdomain, ReadFiles(dir), ct);
            await db.SaveChangesAsync(ct);
        }
    }

    private static List<SiteFile> ReadFiles(string dir)
    {
        var files = new List<SiteFile>();
        foreach (var path in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(dir, path).Replace('\\', '/');
            if (rel.Split('/').Any(SkippedFolders.Contains)) continue;
            if (!SiteArchive.AllowedExtensions.Contains(Path.GetExtension(path))) continue;
            if (rel.Equals("listing.json", StringComparison.OrdinalIgnoreCase)) continue;
            files.Add(new SiteFile(rel, File.ReadAllBytes(path)));
        }
        return files;
    }
}
