using System.Net;
using System.Text;
using System.Text.Json;
using OnBazr.Application.Businesses;

namespace OnBazr.Application.Sites;

public sealed record SitemapEntry(string Url, DateTimeOffset? LastModified = null);

/// <summary>Builds robots.txt and sitemap.xml text. Pure functions, no I/O.</summary>
public static class SeoDocuments
{
    /// <summary>robots.txt for the OnBazr directory. Private screens and the API stay out of search results.</summary>
    public static string PlatformRobots(string baseUrl) =>
        "User-agent: *\nAllow: /\nDisallow: /api/\nDisallow: /admin\nDisallow: /login\nDisallow: /manage/\n\n" +
        $"Sitemap: {baseUrl.TrimEnd('/')}/sitemap.xml\n";

    /// <summary>robots.txt for a shop's own site. <paramref name="shopRoot"/> is the site root URL ending in a slash.</summary>
    public static string ShopRobots(string shopRoot) =>
        $"User-agent: *\nAllow: /\n\nSitemap: {shopRoot.TrimEnd('/')}/sitemap.xml\n";

    /// <summary>
    /// Adds the canonical address and structured data to the directory's home page, so search engines can read
    /// the listings without running scripts. Only details the listing already has are included.
    /// </summary>
    public static string DirectoryPage(string html, string baseUrl, IReadOnlyList<BusinessSummary> listings)
    {
        var home = baseUrl.TrimEnd('/') + "/";
        var graph = new List<object>
        {
            new Dictionary<string, object> { ["@type"] = "WebSite", ["name"] = "OnBazr", ["url"] = home }
        };
        if (listings.Count > 0)
            graph.Add(new Dictionary<string, object>
            {
                ["@type"] = "ItemList",
                ["itemListElement"] = listings.Select((b, i) => new Dictionary<string, object>
                {
                    ["@type"] = "ListItem", ["position"] = i + 1, ["item"] = LocalBusiness(b)
                }).ToList()
            });

        // The default JSON encoder escapes "<", so listing text can never close the script element.
        var json = JsonSerializer.Serialize(new Dictionary<string, object> { ["@context"] = "https://schema.org", ["@graph"] = graph });
        var url = WebUtility.HtmlEncode(home);
        var head = $"<link rel=\"canonical\" href=\"{url}\" />\n<meta property=\"og:url\" content=\"{url}\" />\n" +
                   $"<script type=\"application/ld+json\">{json}</script>\n";
        var end = html.IndexOf("</head>", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? html : html.Insert(end, head);
    }

    private static Dictionary<string, object> LocalBusiness(BusinessSummary b)
    {
        var o = new Dictionary<string, object> { ["@type"] = "LocalBusiness", ["name"] = b.Name };
        if (!string.IsNullOrWhiteSpace(b.Url)) o["url"] = b.Url;
        if (!string.IsNullOrWhiteSpace(b.Tagline)) o["description"] = b.Tagline;
        if (!string.IsNullOrWhiteSpace(b.Area))
            o["address"] = new Dictionary<string, object> { ["@type"] = "PostalAddress", ["addressLocality"] = b.Area };
        return o;
    }

    public static string Sitemap(IEnumerable<SitemapEntry> entries)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        foreach (var e in entries)
        {
            sb.Append("  <url><loc>").Append(WebUtility.HtmlEncode(e.Url)).Append("</loc>");
            if (e.LastModified is { } m) sb.Append("<lastmod>").Append(m.UtcDateTime.ToString("yyyy-MM-dd")).Append("</lastmod>");
            sb.Append("</url>\n");
        }
        return sb.Append("</urlset>\n").ToString();
    }
}
