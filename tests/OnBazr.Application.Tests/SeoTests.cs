using OnBazr.Application.Sites;

namespace OnBazr.Application.Tests;

public class SeoTests
{
    [Fact]
    public void Platform_robots_blocks_private_areas_and_points_to_the_sitemap()
    {
        var r = SeoDocuments.PlatformRobots("https://onbazr.test/");
        Assert.Contains("Disallow: /api/", r);
        Assert.Contains("Disallow: /admin", r);
        Assert.Contains("Disallow: /login", r);
        Assert.Contains("Disallow: /manage/", r);
        Assert.Contains("Sitemap: https://onbazr.test/sitemap.xml", r);
        Assert.DoesNotContain("//sitemap", r);
    }

    [Fact]
    public void Shop_robots_allows_everything_and_points_to_its_own_sitemap()
    {
        var r = SeoDocuments.ShopRobots("https://lakhani.onbazr.test/");
        Assert.Contains("Allow: /", r);
        Assert.DoesNotContain("Disallow", r);
        Assert.Contains("Sitemap: https://lakhani.onbazr.test/sitemap.xml", r);
    }

    [Fact]
    public void Sitemap_lists_urls_with_dates_and_escapes_special_characters()
    {
        var xml = SeoDocuments.Sitemap([
            new SitemapEntry("https://onbazr.test/"),
            new SitemapEntry("https://onbazr.test/sites/a-b/?x=1&y=2", new DateTimeOffset(2026, 12, 21, 23, 0, 0, TimeSpan.FromHours(5.5)))]);
        var doc = System.Xml.Linq.XDocument.Parse(xml);
        var ns = doc.Root!.Name.Namespace;
        var urls = doc.Root.Elements(ns + "url").ToList();
        Assert.Equal(2, urls.Count);
        Assert.Equal("https://onbazr.test/sites/a-b/?x=1&y=2", urls[1].Element(ns + "loc")!.Value);
        Assert.Equal("2026-12-21", urls[1].Element(ns + "lastmod")!.Value);
        Assert.Null(urls[0].Element(ns + "lastmod"));
    }
}
