using System.Net;
using System.Text;

namespace OnBazr.Application.Sites;

public sealed record SiteFile(string Path, byte[] Content);

/// <summary>Turns template + form content into plain static files (index.html and style.css). Pure and deterministic.</summary>
public static class TemplateRenderer
{
    /// <param name="orderShop">The shop's address name. When given, and the shop lists products and has orders on, the page gets a cart and checkout.</param>
    public static IReadOnlyList<SiteFile> Render(Theme t, SiteContent c, string? canonicalBaseUrl = null, string? orderShop = null)
    {
        var cart = !string.IsNullOrWhiteSpace(orderShop) && c.OrdersOn && c.Products is { Count: > 0 };
        var html = new StringBuilder();
        var title = E(c.ShopName) + (string.IsNullOrWhiteSpace(c.Tagline) ? "" : ": " + E(c.Tagline));
        var desc = E(Truncate(!string.IsNullOrWhiteSpace(c.About) ? c.About! : (c.Tagline ?? c.ShopName), 155));

        html.Append("<!DOCTYPE html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<title>").Append(title).Append("</title>\n")
            .Append("<meta name=\"description\" content=\"").Append(desc).Append("\">\n")
            .Append("<meta property=\"og:title\" content=\"").Append(E(c.ShopName)).Append("\">\n")
            .Append("<meta property=\"og:description\" content=\"").Append(desc).Append("\">\n")
            .Append("<meta property=\"og:type\" content=\"website\">\n")
            .Append("<meta name=\"twitter:card\" content=\"summary\">\n");
        if (!string.IsNullOrWhiteSpace(canonicalBaseUrl))
            html.Append("<link rel=\"canonical\" href=\"").Append(E(canonicalBaseUrl!)).Append("\">\n")
                .Append("<meta property=\"og:url\" content=\"").Append(E(canonicalBaseUrl!)).Append("\">\n");
        html.Append("<link rel=\"stylesheet\" href=\"style.css\">\n")
            .Append("<script type=\"application/ld+json\">").Append(JsonLd(c)).Append("</script>\n")
            .Append("</head>\n<body class=\"layout-").Append(t.Layout.ToString().ToLowerInvariant()).Append("\">\n");

        html.Append("<header class=\"site-header\"><strong>").Append(E(c.ShopName)).Append("</strong><nav>");
        if (!string.IsNullOrWhiteSpace(c.About)) html.Append("<a href=\"#about\">About</a>");
        if (c.Products is { Count: > 0 }) html.Append("<a href=\"#products\">Products</a>");
        html.Append("<a href=\"#contact\">Contact</a></nav></header>\n");

        html.Append("<section class=\"hero\"><div class=\"hero-text\"><h1>").Append(E(c.ShopName)).Append("</h1>");
        if (!string.IsNullOrWhiteSpace(c.Tagline)) html.Append("<p class=\"lead\">").Append(E(c.Tagline!)).Append("</p>");
        var wa = Digits(c.WhatsApp);
        if (wa.Length > 0) html.Append("<a class=\"btn\" href=\"https://wa.me/").Append(wa).Append("\" rel=\"noopener\">Chat on WhatsApp</a>");
        else if (Digits(c.Phone).Length > 0) html.Append("<a class=\"btn\" href=\"tel:").Append(Digits(c.Phone, keepPlus: true)).Append("\">Call us</a>");
        html.Append("</div>");
        if (t.Layout == Layout.Split)
            html.Append("<div class=\"hero-art\" aria-hidden=\"true\">").Append(E(c.ShopName.Trim()[..1].ToUpperInvariant())).Append("</div>");
        html.Append("</section>\n<main>\n");

        if (!string.IsNullOrWhiteSpace(c.About))
            html.Append("<section id=\"about\"><h2>About us</h2><p>").Append(E(c.About!).Replace("\n", "<br>")).Append("</p></section>\n");

        if (c.Products is { Count: > 0 })
        {
            html.Append("<section id=\"products\"><h2>Products</h2>");
            // The owner's own categories, in the order they first appear. Products with none go last.
            var groups = c.Products
                .GroupBy(p => (p.Group ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Key.Length > 0).ToList();
            var loose = c.Products.Where(p => string.IsNullOrWhiteSpace(p.Group)).ToList();
            if (groups.Count == 0)
                AppendProducts(html, loose, cart);
            else
            {
                if (groups.Count + (loose.Count > 0 ? 1 : 0) > 1)
                {
                    html.Append("<p class=\"cats\">");
                    for (var i = 0; i < groups.Count; i++)
                        html.Append("<a href=\"#cat-").Append(i).Append("\">").Append(E(groups[i].Key)).Append("</a>");
                    if (loose.Count > 0) html.Append("<a href=\"#cat-more\">More</a>");
                    html.Append("</p>");
                }
                for (var i = 0; i < groups.Count; i++)
                {
                    html.Append("<div class=\"group\" id=\"cat-").Append(i).Append("\"><h3 class=\"group-name\">").Append(E(groups[i].Key)).Append("</h3>");
                    AppendProducts(html, groups[i], cart);
                    html.Append("</div>");
                }
                if (loose.Count > 0)
                {
                    html.Append("<div class=\"group\" id=\"cat-more\"><h3 class=\"group-name\">More</h3>");
                    AppendProducts(html, loose, cart);
                    html.Append("</div>");
                }
            }
            html.Append("</section>\n");
        }

        html.Append("<section id=\"contact\"><h2>Visit or contact us</h2><ul class=\"contact\">");
        if (!string.IsNullOrWhiteSpace(c.Address)) html.Append("<li><strong>Address</strong> ").Append(E(c.Address!)).Append("</li>");
        if (!string.IsNullOrWhiteSpace(c.Hours)) html.Append("<li><strong>Hours</strong> ").Append(E(c.Hours!)).Append("</li>");
        if (Digits(c.Phone).Length > 0) html.Append("<li><strong>Phone</strong> <a href=\"tel:").Append(Digits(c.Phone, true)).Append("\">").Append(E(c.Phone!)).Append("</a></li>");
        if (!string.IsNullOrWhiteSpace(c.Email) && c.Email!.Contains('@')) html.Append("<li><strong>Email</strong> <a href=\"mailto:").Append(E(c.Email!)).Append("\">").Append(E(c.Email!)).Append("</a></li>");
        if (!string.IsNullOrWhiteSpace(c.InstagramUrl)) html.Append("<li><a rel=\"noopener nofollow\" href=\"").Append(E(c.InstagramUrl!)).Append("\">Instagram</a></li>");
        if (!string.IsNullOrWhiteSpace(c.FacebookUrl)) html.Append("<li><a rel=\"noopener nofollow\" href=\"").Append(E(c.FacebookUrl!)).Append("\">Facebook</a></li>");
        html.Append("</ul></section>\n</main>\n<footer>Listed on OnBazr</footer>\n");
        if (cart)
            html.Append(CartKit.Markup).Append("\n<script>").Append(CartKit.ScriptFor(orderShop!.Trim().ToLowerInvariant(), Digits(c.WhatsApp))).Append("</script>\n");
        html.Append("</body>\n</html>\n");

        return
        [
            new SiteFile("index.html", Encoding.UTF8.GetBytes(html.ToString())),
            new SiteFile("style.css", Encoding.UTF8.GetBytes(Css(t) + (cart ? "\n" + CartKit.Css : "")))
        ];
    }

    private static void AppendProducts(StringBuilder html, IEnumerable<ProductItem> products, bool cart)
    {
        html.Append("<ul class=\"products\">");
        foreach (var p in products)
        {
            html.Append("<li class=\"product\"");
            if (cart) html.Append(" data-name=\"").Append(E(p.Name)).Append("\" data-price=\"").Append(E(p.Price ?? "")).Append('"');
            html.Append('>');
            if (!string.IsNullOrWhiteSpace(p.ImageUrl))
                html.Append("<img loading=\"lazy\" alt=\"").Append(E(p.Name)).Append("\" src=\"").Append(E(p.ImageUrl!)).Append("\">");
            html.Append("<h3>").Append(E(p.Name)).Append("</h3>");
            if (!string.IsNullOrWhiteSpace(p.Description)) html.Append("<p>").Append(E(p.Description!)).Append("</p>");
            if (!string.IsNullOrWhiteSpace(p.Price)) html.Append("<p class=\"price\">").Append(E(p.Price!)).Append("</p>");
            if (cart) html.Append("<div class=\"buy\"><button type=\"button\" class=\"add\">Add to cart</button><button type=\"button\" class=\"buynow\">Buy now</button></div>");
            html.Append("</li>");
        }
        html.Append("</ul>");
    }

    private static string E(string s) => WebUtility.HtmlEncode(s);
    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n].TrimEnd() + "...";

    private static string Digits(string? s, bool keepPlus = false) =>
        new((s ?? "").Where(ch => char.IsAsciiDigit(ch) || (keepPlus && ch == '+')).ToArray());

    private static string JsonLd(SiteContent c)
    {
        var o = new Dictionary<string, object?> { ["@context"] = "https://schema.org", ["@type"] = "LocalBusiness", ["name"] = c.ShopName };
        if (!string.IsNullOrWhiteSpace(c.Tagline)) o["description"] = c.Tagline;
        if (!string.IsNullOrWhiteSpace(c.Phone)) o["telephone"] = c.Phone;
        if (!string.IsNullOrWhiteSpace(c.Address)) o["address"] = c.Address;
        // Escape "<" so the data can never close the script element.
        return System.Text.Json.JsonSerializer.Serialize(o).Replace("<", "\\u003c");
    }

    private static string Css(Theme t) => $$$"""
:root{--bg:{{{t.Bg}}};--surface:{{{t.Surface}}};--ink:{{{t.Ink}}};--muted:{{{t.Muted}}};--accent:{{{t.Accent}}};--accent-ink:{{{t.AccentInk}}}}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--ink);font-family:{{{t.Font}}};line-height:1.6}
a{color:var(--accent)}
.site-header{display:flex;justify-content:space-between;align-items:center;padding:14px 20px;background:var(--surface);border-bottom:1px solid color-mix(in srgb,var(--ink) 12%,transparent)}
.site-header nav a{margin-left:16px;text-decoration:none;color:var(--ink)}
.hero{padding:56px 20px;max-width:1000px;margin:0 auto}
.hero h1{font-size:clamp(2rem,6vw,3.4rem);margin:0 0 8px}
.lead{font-size:1.2rem;color:var(--muted);margin:0 0 20px}
.btn{display:inline-block;background:var(--accent);color:var(--accent-ink);padding:12px 20px;border-radius:8px;text-decoration:none;font-weight:600}
main{max-width:1000px;margin:0 auto;padding:0 20px 40px}
section{margin:32px 0}
h2{border-bottom:2px solid var(--accent);display:inline-block;padding-bottom:4px}
.products{list-style:none;padding:0;display:grid;grid-template-columns:repeat(auto-fill,minmax(210px,1fr));gap:16px}
.product{background:var(--surface);border-radius:10px;padding:14px;border:1px solid color-mix(in srgb,var(--ink) 10%,transparent)}
.product img{width:100%;aspect-ratio:4/3;object-fit:cover;border-radius:8px}
.product h3{margin:8px 0 4px}.price{font-weight:700;color:var(--accent)}
.cats{display:flex;flex-wrap:wrap;gap:8px;margin:12px 0 4px}
.cats a{padding:6px 14px;border-radius:999px;border:1px solid var(--accent);text-decoration:none;color:var(--accent);font-weight:600}
.group{margin-top:24px}.group-name{margin:0 0 10px;font-size:1.3rem}
.contact{list-style:none;padding:0}.contact li{margin:6px 0}
footer{text-align:center;color:var(--muted);padding:24px;font-size:.9rem}
.layout-centered .hero{text-align:center}
.layout-banner .hero{max-width:none;background:var(--accent);color:var(--accent-ink)}
.layout-banner .hero .lead{color:inherit;opacity:.9}.layout-banner .hero .btn{background:var(--accent-ink);color:var(--accent)}
.layout-banner .hero-text{max-width:1000px;margin:0 auto}
.layout-split .hero{display:grid;grid-template-columns:1.3fr 1fr;gap:24px;align-items:center}
.hero-art{display:grid;place-items:center;aspect-ratio:1;border-radius:20px;background:var(--accent);color:var(--accent-ink);font-size:6rem;font-weight:700}
.layout-minimal .hero{padding:32px 20px}.layout-minimal .product{border:0;background:transparent;padding:0}
.layout-cards .product{box-shadow:0 6px 18px color-mix(in srgb,var(--ink) 14%,transparent);border:0}
@media(max-width:640px){.layout-split .hero{grid-template-columns:1fr}.hero-art{display:none}}
""";
}
