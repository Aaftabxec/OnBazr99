using System.Text.Json;
using OnBazr.Application.Common;

namespace OnBazr.Application.Sites;

/// <summary>One product. <paramref name="Group"/> is the shop's own category for it, such as "Sarees" or "Desserts".</summary>
public sealed record ProductItem(string Name, string? Price, string? Description, string? ImageUrl, string? Group = null);

/// <summary>What a shop owner fills in on the template form.</summary>
public sealed record SiteContent(
    string ShopName, string? Tagline, string? About, string? Phone, string? WhatsApp, string? Email,
    string? Address, string? Hours, string? InstagramUrl, string? FacebookUrl, IReadOnlyList<ProductItem>? Products,
    bool? AcceptOrders = null)
{
    /// <summary>Visitors can add to a cart and place an order unless the owner switched it off. Content saved before this existed counts as on.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool OrdersOn => AcceptOrders != false;

    public const int MaxProducts = 300;
    public const int MaxGroups = 30;
    public const int MaxGroupLength = 40;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static SiteContent? FromJson(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<SiteContent>(json, Json);

    /// <summary>Returns an error message, or null when the content is acceptable.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(ShopName) || ShopName.Length > 120) return "Shop name is required (up to 120 characters).";
        if (Over(Tagline, 200)) return "Tagline is too long (200 characters).";
        if (Over(About, 2000)) return "About text is too long (2000 characters).";
        if (Over(Phone, 20) || Over(WhatsApp, 20)) return "Phone numbers are too long.";
        if (Over(Email, 254) || (!string.IsNullOrWhiteSpace(Email) && !Email.Contains('@'))) return "Email address is not valid.";
        if (Over(Address, 300) || Over(Hours, 300)) return "Address and hours are limited to 300 characters.";
        if (!SafeUrl(InstagramUrl) || !SafeUrl(FacebookUrl)) return "Social links must be http or https URLs.";
        var products = Products ?? [];
        if (products.Count > MaxProducts) return $"At most {MaxProducts} products are allowed.";
        if (products.Select(p => (p.Group ?? "").Trim()).Where(g => g.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count() > MaxGroups)
            return $"At most {MaxGroups} product categories are allowed.";
        foreach (var p in products)
        {
            if (string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 120) return "Every product needs a name (up to 120 characters).";
            if (Over(p.Price, 40) || Over(p.Description, 300)) return "Product price or description is too long.";
            if (Over(p.Group?.Trim(), MaxGroupLength)) return $"A product category can be at most {MaxGroupLength} characters.";
            if (!SafeUrl(p.ImageUrl) && !string.IsNullOrWhiteSpace(p.ImageUrl) && !p.ImageUrl.StartsWith("images/", StringComparison.Ordinal))
                return "Product images must be http or https URLs or uploaded images.";
        }
        return null;
    }

    private static bool Over(string? s, int max) => s is not null && s.Length > max;

    private static bool SafeUrl(string? url) =>
        string.IsNullOrWhiteSpace(url) ||
        (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp));
}

public sealed record SiteInfo(string Source, string? TemplateId, SiteContent? Content, DateTimeOffset? UpdatedAt);
public sealed record TemplateInfo(
    string Id, string CategorySlug, string Name, string Layout, string Accent, string Background,
    string Surface, string Ink, string AccentInk, bool Serif);
