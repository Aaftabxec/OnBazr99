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

        var wa = Digits(c.WhatsApp);
        var tel = Digits(c.Phone, keepPlus: true);
        var hasPhone = Digits(c.Phone).Length > 0;
        var hasProducts = c.Products is { Count: > 0 };
        var initial = E(System.Globalization.StringInfo.GetNextTextElement(c.ShopName.Trim()).ToUpperInvariant());
        // One list of pages, used by both the header and the footer so they never disagree.
        var links = new StringBuilder("<a href=\"#home\">Home</a>");
        if (!string.IsNullOrWhiteSpace(c.About)) links.Append("<a href=\"#about\">About</a>");
        if (hasProducts) links.Append("<a href=\"#products\">Products</a>");
        links.Append("<a href=\"#contact\">Contact</a>");
        var action = wa.Length > 0 ? $"href=\"https://wa.me/{wa}\" rel=\"noopener\">Chat on WhatsApp"
            : hasPhone ? $"href=\"tel:{tel}\">Call us" : null;

        html.Append("<header class=\"site-header\"><div class=\"wrap\"><a class=\"brand\" href=\"#home\"><span class=\"mark\" aria-hidden=\"true\">")
            .Append(initial).Append("</span><strong>").Append(E(c.ShopName)).Append("</strong></a><nav aria-label=\"Main\">")
            .Append(links).Append("</nav>");
        if (action is not null) html.Append("<a class=\"btn small\" ").Append(action).Append("</a>");
        html.Append("</div></header>\n");

        html.Append("<section class=\"hero\" id=\"home\"><div class=\"wrap\"><div class=\"hero-text\"><h1>").Append(E(c.ShopName)).Append("</h1>");
        if (!string.IsNullOrWhiteSpace(c.Tagline)) html.Append("<p class=\"lead\">").Append(E(c.Tagline!)).Append("</p>");
        html.Append("<p class=\"actions\">");
        if (action is not null) html.Append("<a class=\"btn\" ").Append(action).Append("</a>");
        html.Append(hasProducts
            ? "<a class=\"btn ghost\" href=\"#products\">View products</a>"
            : "<a class=\"btn ghost\" href=\"#contact\">Contact us</a>");
        html.Append("</p></div>");
        if (t.Layout == Layout.Split)
        {
            var photo = c.Products?.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.ImageUrl))?.ImageUrl;
            html.Append("<div class=\"hero-art\" aria-hidden=\"true\">")
                .Append(photo is null ? initial : $"<img alt=\"\" src=\"{E(photo)}\">").Append("</div>");
        }
        html.Append("</div></section>\n");

        var facts = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(c.Address)) facts.Append("<li><strong>Find us</strong>").Append(E(c.Address!)).Append("</li>");
        if (!string.IsNullOrWhiteSpace(c.Hours)) facts.Append("<li><strong>Open</strong>").Append(E(c.Hours!)).Append("</li>");
        if (hasPhone) facts.Append("<li><strong>Call</strong><a href=\"tel:").Append(tel).Append("\">").Append(E(c.Phone!)).Append("</a></li>");
        if (facts.Length > 0) html.Append("<div class=\"wrap\"><ul class=\"facts\">").Append(facts).Append("</ul></div>\n");
        html.Append("<main>\n");

        if (!string.IsNullOrWhiteSpace(c.About))
            html.Append("<section id=\"about\"><div class=\"wrap\"><h2>About us</h2><p class=\"prose\">").Append(E(c.About!).Replace("\n", "<br>")).Append("</p></div></section>\n");

        if (c.Products is { Count: > 0 })
        {
            html.Append("<section id=\"products\"><div class=\"wrap\"><h2>Products</h2>");
            // Once any product has a photo, the others get a placeholder so the cards line up.
            var photos = c.Products.Any(p => !string.IsNullOrWhiteSpace(p.ImageUrl));
            // The owner's own categories, in the order they first appear. Products with none go last.
            var groups = c.Products
                .GroupBy(p => (p.Group ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Key.Length > 0).ToList();
            var loose = c.Products.Where(p => string.IsNullOrWhiteSpace(p.Group)).ToList();
            if (groups.Count == 0)
                AppendProducts(html, loose, cart, photos);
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
                    AppendProducts(html, groups[i], cart, photos);
                    html.Append("</div>");
                }
                if (loose.Count > 0)
                {
                    html.Append("<div class=\"group\" id=\"cat-more\"><h3 class=\"group-name\">More</h3>");
                    AppendProducts(html, loose, cart, photos);
                    html.Append("</div>");
                }
            }
            html.Append("</div></section>\n");
        }

        var hasEmail = !string.IsNullOrWhiteSpace(c.Email) && c.Email!.Contains('@');
        var contact = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(c.Address)) contact.Append("<li><strong>Address</strong> ").Append(E(c.Address!)).Append("</li>");
        if (!string.IsNullOrWhiteSpace(c.Hours)) contact.Append("<li><strong>Hours</strong> ").Append(E(c.Hours!)).Append("</li>");
        if (hasPhone) contact.Append("<li><strong>Phone</strong> <a href=\"tel:").Append(tel).Append("\">").Append(E(c.Phone!)).Append("</a></li>");
        if (hasEmail) contact.Append("<li><strong>Email</strong> <a href=\"mailto:").Append(E(c.Email!)).Append("\">").Append(E(c.Email!)).Append("</a></li>");
        var social = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(c.InstagramUrl)) social.Append("<a rel=\"noopener nofollow\" href=\"").Append(E(c.InstagramUrl!)).Append("\">Instagram</a>");
        if (!string.IsNullOrWhiteSpace(c.FacebookUrl)) social.Append("<a rel=\"noopener nofollow\" href=\"").Append(E(c.FacebookUrl!)).Append("\">Facebook</a>");

        html.Append("<section id=\"contact\"><div class=\"wrap\"><h2>Visit or contact us</h2>");
        if (contact.Length > 0) html.Append("<ul class=\"contact\">").Append(contact).Append("</ul>");
        else html.Append("<p>Contact details are coming soon.</p>");
        var buttons = new StringBuilder();
        if (action is not null) buttons.Append("<a class=\"btn\" ").Append(action).Append("</a>");
        if (!string.IsNullOrWhiteSpace(c.Address))
            buttons.Append("<a class=\"btn ghost\" rel=\"noopener nofollow\" href=\"")
                .Append(E("https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(c.Address!))).Append("\">Get directions</a>");
        if (buttons.Length > 0) html.Append("<p class=\"actions center\">").Append(buttons).Append("</p>");
        html.Append("</div></section>\n</main>\n");

        html.Append("<footer class=\"site-footer\"><div class=\"wrap columns\"><div><h2>").Append(E(c.ShopName)).Append("</h2>");
        if (!string.IsNullOrWhiteSpace(c.Tagline)) html.Append("<p>").Append(E(c.Tagline!)).Append("</p>");
        html.Append("</div><nav aria-label=\"Footer\"><h2>Quick links</h2>").Append(links).Append("</nav>");
        if (contact.Length > 0) html.Append("<div><h2>Contact</h2><ul>").Append(contact).Append("</ul></div>");
        if (social.Length > 0) html.Append("<div class=\"social\"><h2>Follow us</h2>").Append(social).Append("</div>");
        html.Append("</div><div class=\"wrap legal\"><span>&copy; ").Append(E(c.ShopName))
            .Append(". All rights reserved.</span><span>Listed on OnBazr</span></div></footer>\n");
        if (cart)
            html.Append(CartKit.Markup).Append("\n<script>").Append(CartKit.ScriptFor(orderShop!.Trim().ToLowerInvariant(), Digits(c.WhatsApp))).Append("</script>\n");
        html.Append("</body>\n</html>\n");

        return
        [
            new SiteFile("index.html", Encoding.UTF8.GetBytes(html.ToString())),
            new SiteFile("style.css", Encoding.UTF8.GetBytes(Css(t) + (cart ? "\n" + CartKit.Css : "")))
        ];
    }

    private static void AppendProducts(StringBuilder html, IEnumerable<ProductItem> products, bool cart, bool photos)
    {
        html.Append("<ul class=\"products\">");
        foreach (var p in products)
        {
            html.Append("<li class=\"product\"");
            if (cart) html.Append(" data-name=\"").Append(E(p.Name)).Append("\" data-price=\"").Append(E(p.Price ?? "")).Append('"');
            html.Append('>');
            if (!string.IsNullOrWhiteSpace(p.ImageUrl))
                html.Append("<img loading=\"lazy\" alt=\"").Append(E(p.Name)).Append("\" src=\"").Append(E(p.ImageUrl!)).Append("\">");
            else if (photos)
                html.Append("<span class=\"no-photo\" aria-hidden=\"true\">").Append(E(System.Globalization.StringInfo.GetNextTextElement(p.Name.Trim()).ToUpperInvariant())).Append("</span>");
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
html{scroll-behavior:smooth}
body{margin:0;background:var(--bg);color:var(--ink);font-family:system-ui,'Segoe UI',Roboto,sans-serif;font-size:1rem;line-height:1.65;overflow-wrap:anywhere}
h1,h2,h3,.brand{font-family:{{{t.Font}}};line-height:1.2}
a{color:var(--accent)}
img{max-width:100%}
.wrap{width:100%;max-width:1120px;margin:0 auto;padding:0 24px}
[id]{scroll-margin-top:84px}
.site-header{position:sticky;top:0;z-index:40;background:var(--surface);border-bottom:1px solid color-mix(in srgb,var(--ink) 10%,transparent)}
.site-header .wrap{display:flex;align-items:center;gap:28px;min-height:68px}
.brand{display:flex;align-items:center;gap:12px;margin-right:auto;min-width:0;text-decoration:none;color:var(--ink);font-size:1.2rem}
.mark{display:grid;place-items:center;width:40px;height:40px;flex:none;border-radius:12px;background:var(--accent);color:var(--accent-ink);font-weight:700}
.site-header nav{display:flex;gap:26px;white-space:nowrap}
.site-header nav a{text-decoration:none;color:var(--ink);font-weight:600;font-size:.95rem}
.site-header nav a:hover,.site-footer a:hover{color:var(--accent);text-decoration:underline}
.btn{display:inline-block;background:var(--accent);color:var(--accent-ink);padding:12px 24px;border:2px solid var(--accent);border-radius:999px;text-decoration:none;font-weight:600;text-align:center}
.btn.ghost{background:transparent;color:inherit;border-color:currentColor}
.btn.small{padding:6px 16px;font-size:.9rem;white-space:nowrap}
.actions{display:flex;flex-wrap:wrap;gap:12px;margin:0}
.center{justify-content:center;margin-top:28px}
.hero{padding:88px 0;background:radial-gradient(circle at 85% 0,color-mix(in srgb,var(--accent) 22%,transparent),transparent 55%),color-mix(in srgb,var(--accent) 7%,var(--bg))}
.hero h1{font-size:clamp(2.2rem,5.5vw,3.8rem);margin:0 0 16px;letter-spacing:-.01em}
.lead{font-size:clamp(1.05rem,2vw,1.3rem);color:var(--muted);margin:0 0 32px;max-width:36em}
.facts{list-style:none;margin:0;padding:24px 0;display:flex;flex-wrap:wrap;justify-content:center;gap:16px 48px;text-align:center;border-bottom:1px solid color-mix(in srgb,var(--ink) 10%,transparent)}
.facts li{max-width:320px}
.facts strong{display:block;color:var(--muted);font-size:.75rem;text-transform:uppercase;letter-spacing:.08em}
main section{padding:72px 0}
main section:nth-child(even){background:color-mix(in srgb,var(--ink) 4%,var(--bg))}
main h2{text-align:center;font-size:clamp(1.6rem,3vw,2.1rem);margin:0 0 36px}
main h2::after{content:"";display:block;width:56px;height:4px;border-radius:4px;background:var(--accent);margin:12px auto 0}
.prose{max-width:68ch;margin:0 auto;text-align:center;font-size:1.08rem}
.products{list-style:none;margin:0;padding:0;display:flex;flex-wrap:wrap;justify-content:center;gap:24px}
.product{display:flex;flex-direction:column;flex:0 1 calc((100% - 48px)/3);min-width:240px;background:var(--surface);border-radius:14px;padding:20px;border:1px solid color-mix(in srgb,var(--ink) 10%,transparent);overflow:hidden}
.product img,.no-photo{display:block;width:calc(100% + 40px);max-width:none;margin:-20px -20px 16px;aspect-ratio:4/3;object-fit:cover}
.no-photo{display:grid;place-items:center;background:color-mix(in srgb,var(--accent) 16%,var(--surface));font-size:3rem;font-weight:700}
.product h3{margin:0 0 6px;font-size:1.15rem}
.product p{margin:0 0 8px;color:var(--muted)}
.product .price{color:var(--ink);font-weight:700;font-size:1.2rem}
.product .buy{margin-top:auto;padding-top:12px}
.buy button{flex:1}
.cats{display:flex;flex-wrap:wrap;justify-content:center;gap:10px;margin:0 0 12px}
.cats a{padding:6px 16px;border-radius:999px;border:1px solid var(--accent);text-decoration:none;color:var(--ink);font-weight:600}
.group{margin-top:40px}.group-name{margin:0 0 20px;font-size:1.35rem;text-align:center}
.contact{list-style:none;margin:0;padding:0;display:flex;flex-wrap:wrap;justify-content:center;gap:20px}
.contact li{flex:1 1 220px;max-width:340px;text-align:center;background:var(--surface);padding:24px 20px;border-radius:14px;border:1px solid color-mix(in srgb,var(--ink) 10%,transparent)}
.contact strong{display:block;margin-bottom:4px;color:var(--muted);font-size:.75rem;text-transform:uppercase;letter-spacing:.08em}
#contact>.wrap>p:not(.actions){text-align:center}
.site-footer{background:var(--surface);border-top:4px solid var(--accent);padding:56px 0 24px;font-size:.95rem}
.columns{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,1fr));gap:32px}
.site-footer h2{font-size:1.05rem;margin:0 0 14px}
.site-footer p{margin:0;color:var(--muted)}
.site-footer ul{list-style:none;margin:0;padding:0}.site-footer li{margin-bottom:8px}
.site-footer li strong{color:var(--muted);font-weight:600}
.site-footer nav a,.social a{display:block;margin-bottom:8px;text-decoration:none;color:var(--ink)}
.legal{display:flex;flex-wrap:wrap;justify-content:space-between;gap:8px;margin-top:36px;padding-top:20px;border-top:1px solid color-mix(in srgb,var(--ink) 12%,transparent);color:var(--muted);font-size:.85rem}
body:has(.cart-open) .site-footer{padding-bottom:88px}
.layout-centered .hero{text-align:center}.layout-centered .lead{margin-inline:auto}.layout-centered .hero .actions{justify-content:center}
.layout-banner .hero{background:linear-gradient(135deg,var(--accent),color-mix(in srgb,var(--accent) 75%,#000));color:var(--accent-ink);text-align:center}
.layout-banner .hero .lead{color:inherit;opacity:.92;margin-inline:auto}.layout-banner .hero .actions{justify-content:center}
.layout-banner .hero .btn{background:var(--accent-ink);border-color:var(--accent-ink);color:var(--accent)}
.layout-banner .hero .btn.ghost{background:transparent;color:var(--accent-ink)}
.layout-split .hero .wrap{display:grid;grid-template-columns:1.2fr 1fr;gap:48px;align-items:center}
.hero-art{display:grid;place-items:center;aspect-ratio:1;max-width:420px;width:100%;justify-self:end;overflow:hidden;border-radius:24px;background:var(--accent);color:var(--accent-ink);font-size:7rem;font-weight:700}
.hero-art img{width:100%;height:100%;object-fit:cover}
.layout-minimal .hero{background:var(--bg);padding:64px 0;border-bottom:1px solid color-mix(in srgb,var(--ink) 10%,transparent)}
.layout-minimal .product{border-radius:4px;box-shadow:none}
.layout-cards .product{box-shadow:0 10px 28px color-mix(in srgb,var(--ink) 12%,transparent);border:0}
@media(max-width:900px){.product{flex-basis:calc((100% - 24px)/2)}}
@media(max-width:720px){.wrap{padding:0 16px}.site-header{position:static}.site-header .wrap{flex-wrap:wrap;gap:0 12px;padding-top:10px}
.site-header .btn{display:none}
.site-header nav{order:3;width:100%;justify-content:space-between;gap:12px;overflow-x:auto;padding:10px 0}
.hero{padding:48px 0;text-align:center}.lead{margin-inline:auto}.hero .actions{justify-content:center}
.layout-split .hero .wrap{grid-template-columns:1fr;gap:32px}.hero-art{justify-self:center;max-width:260px;font-size:4.5rem}
main section{padding:48px 0}.product{flex-basis:100%;max-width:400px}.actions .btn{flex:1 1 220px;max-width:320px}
.facts{flex-direction:column;align-items:center}.columns{grid-template-columns:1fr;text-align:center}.legal{justify-content:center;text-align:center}}
""";
}
