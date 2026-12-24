using System.Text.Json;
using OnBazr.Application.Businesses;
using OnBazr.Application.Sites;

namespace OnBazr.Application.Tests;

public class DirectoryPageTests
{
    private const string Shell = "<html><head><title>OnBazr</title></head><body></body></html>";

    private static BusinessSummary Shop(string name, string? url) =>
        new(Guid.NewGuid(), name, "s", "perfume", "Khade Bazar", "", [], null, null, url);

    private static JsonElement Data(string html)
    {
        const string open = "<script type=\"application/ld+json\">";
        var start = html.IndexOf(open, StringComparison.Ordinal) + open.Length;
        return JsonDocument.Parse(html[start..html.IndexOf("</script>", start, StringComparison.Ordinal)]).RootElement;
    }

    [Fact]
    public void Adds_canonical_and_the_listings_inside_the_head()
    {
        var html = SeoDocuments.DirectoryPage(Shell, "https://onbazr.test/", [Shop("A", "https://a.test"), Shop("B", null)]);
        Assert.Contains("<link rel=\"canonical\" href=\"https://onbazr.test/\" />", html);
        Assert.True(html.IndexOf("ld+json", StringComparison.Ordinal) < html.IndexOf("</head>", StringComparison.Ordinal));
        var items = Data(html).GetProperty("@graph")[1].GetProperty("itemListElement");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("https://a.test", items[0].GetProperty("item").GetProperty("url").GetString());
        Assert.False(items[1].GetProperty("item").TryGetProperty("url", out _));
        Assert.False(items[1].GetProperty("item").TryGetProperty("description", out _));
    }

    [Fact]
    public void A_shop_name_cannot_break_out_of_the_script()
    {
        var name = "</script><script>alert(1)</script>";
        var html = SeoDocuments.DirectoryPage(Shell, "https://onbazr.test", [Shop(name, null)]);
        Assert.DoesNotContain("<script>alert", html);
        Assert.Equal(name, Data(html).GetProperty("@graph")[1].GetProperty("itemListElement")[0]
            .GetProperty("item").GetProperty("name").GetString());
    }

    [Fact]
    public void With_no_listings_there_is_no_empty_list()
    {
        var html = SeoDocuments.DirectoryPage(Shell, "https://onbazr.test", []);
        Assert.Equal(1, Data(html).GetProperty("@graph").GetArrayLength());
    }
}
