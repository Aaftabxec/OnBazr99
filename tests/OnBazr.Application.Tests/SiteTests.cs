using System.IO.Compression;
using System.Text;
using OnBazr.Application.Common;
using OnBazr.Application.Sites;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class TemplateTests
{
    [Fact]
    public void Catalog_has_five_templates_for_each_of_five_categories()
    {
        var groups = TemplateCatalog.All.GroupBy(t => t.CategorySlug).ToList();
        Assert.Equal(5, groups.Count);
        Assert.All(groups, g => Assert.Equal(5, g.Count()));
        Assert.Equal(25, TemplateCatalog.All.Select(t => t.Id).Distinct().Count());
    }

    [Fact]
    public void Every_template_renders_a_page_with_required_seo_elements()
    {
        var content = new SiteContent("Lakhani Perfumes", "Attars and perfumes", "About text", "+91 98765 43210", null, null, "Khade Bazaar", "10 to 9", null, null,
            [new ProductItem("Oud", "Rs 500", null, null)]);
        foreach (var t in TemplateCatalog.All)
        {
            var html = Encoding.UTF8.GetString(TemplateRenderer.Render(t, content).Single(f => f.Path == "index.html").Content);
            Assert.Contains("<title>Lakhani Perfumes", html);
            Assert.Contains("<h1>Lakhani Perfumes</h1>", html);
            Assert.Contains("name=\"description\"", html);
            Assert.Contains("application/ld+json", html);
        }
    }

    [Fact]
    public void Every_template_has_a_structured_header_and_footer_with_matching_links()
    {
        var full = new SiteContent("Shop", "Tag", "About text", "+91 98765 43210", "919876543210", "a@b.com", "Camp", "10 to 9",
            "https://instagram.com/shop", null, [new ProductItem("Oud", null, null, null)]);
        var bare = new SiteContent("Shop", null, null, null, null, null, null, null, null, null, null);
        static string Page(Theme t, SiteContent c) => Encoding.UTF8.GetString(TemplateRenderer.Render(t, c).Single(f => f.Path == "index.html").Content);
        const string links = "<a href=\"#home\">Home</a><a href=\"#about\">About</a><a href=\"#products\">Products</a><a href=\"#contact\">Contact</a></nav>";

        foreach (var t in TemplateCatalog.All)
        {
            var html = Page(t, full);
            Assert.Equal(3, html.Split(links).Length); // once in the header, once in the footer
            Assert.Contains("<footer class=\"site-footer\">", html);
            Assert.Contains("Follow us", html);

            // Nothing is linked or headed that the owner did not fill in.
            var empty = Page(t, bare);
            Assert.DoesNotContain("#about", empty);
            Assert.DoesNotContain("#products", empty);
            Assert.DoesNotContain("Follow us", empty);
            Assert.DoesNotContain("<h2>Contact</h2>", empty);
        }
    }

    [Fact]
    public void User_content_is_html_encoded()
    {
        var evil = new SiteContent("<script>alert(1)</script>", "\"><img src=x onerror=alert(1)>", "a</script><script>x()", "tel", null, null, null, null, null, null,
            [new ProductItem("<b>x</b>", null, null, "https://e.com/a.png\" onerror=\"x")]);
        var html = Encoding.UTF8.GetString(TemplateRenderer.Render(TemplateCatalog.All[0], evil)[0].Content);
        Assert.DoesNotContain("<script>alert", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.DoesNotContain("a</script><script>x()", html);
        Assert.DoesNotContain("onerror=\"x", html);
    }

    [Fact]
    public void Content_validation_rejects_bad_input()
    {
        SiteContent C(string name = "Shop", string? ig = null, IReadOnlyList<ProductItem>? p = null) =>
            new(name, null, null, null, null, null, null, null, ig, null, p);
        Assert.Null(C().Validate());
        Assert.NotNull(C("").Validate());
        Assert.NotNull(C(ig: "javascript:alert(1)").Validate());
        Assert.NotNull(C(p: Enumerable.Range(0, SiteContent.MaxProducts + 1).Select(i => new ProductItem("p" + i, null, null, null)).ToList()).Validate());
    }

    private static SiteContent WithProducts(params ProductItem[] p) =>
        new("Shop", null, null, null, null, null, null, null, null, null, p);

    [Fact]
    public void A_shop_can_list_hundreds_of_products_in_its_own_categories()
    {
        var many = Enumerable.Range(0, SiteContent.MaxProducts).Select(i => new ProductItem("p" + i, null, null, null, "Group " + i % 10)).ToArray();
        Assert.Null(WithProducts(many).Validate());
        Assert.NotNull(WithProducts(many.Append(new ProductItem("one more", null, null, null)).ToArray()).Validate());
    }

    [Fact]
    public void Product_categories_are_limited_in_length_and_number()
    {
        Assert.NotNull(WithProducts(new ProductItem("x", null, null, null, new string('g', SiteContent.MaxGroupLength + 1))).Validate());
        var tooMany = Enumerable.Range(0, SiteContent.MaxGroups + 1).Select(i => new ProductItem("p" + i, null, null, null, "cat" + i)).ToArray();
        Assert.NotNull(WithProducts(tooMany).Validate());
        // The same name in another case is one category, not two.
        Assert.Null(WithProducts(new ProductItem("a", null, null, null, "Sarees"), new ProductItem("b", null, null, null, " sarees ")).Validate());
    }

    [Fact]
    public void Products_with_no_category_still_render_as_one_plain_list_and_old_saved_content_still_loads()
    {
        var html = Encoding.UTF8.GetString(TemplateRenderer.Render(TemplateCatalog.All[0],
            WithProducts(new ProductItem("Oud", "Rs 1", null, null))).Single(f => f.Path == "index.html").Content);
        Assert.Contains("<h3>Oud</h3>", html);
        Assert.DoesNotContain("class=\"group\"", html);
        Assert.DoesNotContain("class=\"cats\"", html);

        // Content saved before categories existed has no "group" field.
        var old = SiteContent.FromJson("{\"shopName\":\"Old\",\"products\":[{\"name\":\"Attar\",\"price\":\"Rs 5\"}]}");
        Assert.Null(old!.Products![0].Group);
        Assert.Null(old.Validate());
    }

    [Fact]
    public void Categories_become_headings_with_jump_links_and_uncategorised_products_go_last()
    {
        var content = WithProducts(
            new ProductItem("Silk saree", "Rs 4000", null, null, "Sarees"),
            new ProductItem("Gift card", null, null, null),
            new ProductItem("Kurta", null, null, null, "Men"),
            new ProductItem("Cotton saree", null, null, null, "sarees"));
        var html = Encoding.UTF8.GetString(TemplateRenderer.Render(TemplateCatalog.All[0], content).Single(f => f.Path == "index.html").Content);

        Assert.Contains("<h3 class=\"group-name\">Sarees</h3>", html);
        Assert.Contains("<h3 class=\"group-name\">Men</h3>", html);
        Assert.Contains("<h3 class=\"group-name\">More</h3>", html);
        Assert.Contains("<a href=\"#cat-0\">Sarees</a><a href=\"#cat-1\">Men</a><a href=\"#cat-more\">More</a>", html);
        Assert.True(html.IndexOf("Sarees</h3>", StringComparison.Ordinal) < html.IndexOf("Men</h3>", StringComparison.Ordinal));
        Assert.True(html.IndexOf("Men</h3>", StringComparison.Ordinal) < html.IndexOf("More</h3>", StringComparison.Ordinal));
        // The two "Sarees" spellings share one heading.
        Assert.Equal(1, html.Split("class=\"group-name\">Sarees<").Length - 1);
        Assert.True(html.IndexOf("Cotton saree", StringComparison.Ordinal) < html.IndexOf("Men</h3>", StringComparison.Ordinal));
    }

    [Fact]
    public void Category_names_are_html_encoded()
    {
        var html = Encoding.UTF8.GetString(TemplateRenderer.Render(TemplateCatalog.All[0],
            WithProducts(new ProductItem("x", null, null, null, "<script>alert(1)</script>"))).Single(f => f.Path == "index.html").Content);
        Assert.DoesNotContain("<script>alert(1)", html);
        Assert.Contains("&lt;script&gt;", html);
    }
}

public class SiteArchiveTests
{
    private static MemoryStream Zip(params (string Name, string Body)[] entries)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
            foreach (var (name, body) in entries)
            {
                var e = z.CreateEntry(name);
                using var w = new StreamWriter(e.Open());
                w.Write(body);
            }
        ms.Position = 0;
        return ms;
    }

    [Fact]
    public void Accepts_a_normal_static_site() =>
        Assert.Null(SiteArchive.Read(Zip(("index.html", "<h1>hi</h1>"), ("css/a.css", "a{}"), ("img/x.png", "x"))).Error);

    [Fact]
    public void Lifts_a_single_top_level_folder()
    {
        var r = SiteArchive.Read(Zip(("mysite/index.html", "x"), ("mysite/a.css", "x")));
        Assert.Contains(r.Files!, f => f.Path == "index.html");
    }

    [Theory]
    [InlineData("../evil.html")]
    [InlineData("a/../../evil.html")]
    [InlineData("/abs/evil.html")]
    [InlineData("C:/evil.html")]
    [InlineData(".htaccess")]
    [InlineData("app.php")]
    [InlineData("run.exe")]
    [InlineData("web.config")]
    [InlineData("server.aspx")]
    public void Rejects_dangerous_entries(string name) =>
        Assert.NotNull(SiteArchive.Read(Zip(("index.html", "x"), (name, "x"))).Error);

    [Fact]
    public void Requires_index_html() =>
        Assert.Contains("index.html", SiteArchive.Read(Zip(("about.html", "x"))).Error);

    [Fact]
    public void Rejects_oversized_files_even_when_compressed_small()
    {
        var big = new string('a', (int)SiteArchive.MaxFileBytes + 10);
        Assert.NotNull(SiteArchive.Read(Zip(("index.html", "x"), ("big.js", big))).Error);
    }

    private sealed class ForwardOnly(Stream inner) : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] b, int o, int c) => inner.Read(b, o, c);
        public override long Seek(long o, SeekOrigin so) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData("x")]
    [InlineData("not a zip")]
    [InlineData("PK\u0003\u0004garbage that looks like a zip header")]
    public void Garbage_never_throws(string text) =>
        Assert.NotNull(SiteArchive.Read(new ForwardOnly(new MemoryStream(Encoding.UTF8.GetBytes(text)))).Error);

    [Fact]
    public void Rejects_non_zip_input() =>
        Assert.NotNull(SiteArchive.Read(new MemoryStream(Encoding.UTF8.GetBytes("not a zip"))).Error);
}

public class SiteHandlerTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 10, 0, 0, TimeSpan.Zero);

    private sealed class MemoryImages : ISiteImageStore
    {
        public Dictionary<(string, string), (byte[] Content, DateTimeOffset At)> Items = [];
        public Task SaveAsync(string s, string n, byte[] c, CancellationToken ct) { Items[(s, n)] = (c, DateTimeOffset.UtcNow); return Task.CompletedTask; }
        public Task<byte[]?> ReadAsync(string s, string n, CancellationToken ct) => Task.FromResult(Items.TryGetValue((s, n), out var x) ? x.Content : null);
        public Task<IReadOnlyList<StoredImage>> ListAsync(string s, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StoredImage>>(Items.Where(i => i.Key.Item1 == s).Select(i => new StoredImage(i.Key.Item2, i.Value.At)).ToList());
        public Task DeleteAsync(string s, string n, CancellationToken ct) { Items.Remove((s, n)); return Task.CompletedTask; }
    }

    private sealed class MemoryStorage : ISiteStorage
    {
        public Dictionary<string, IReadOnlyList<SiteFile>> Sites = [];
        public Task ReplaceAsync(string s, IReadOnlyList<SiteFile> f, CancellationToken ct) { Sites[s] = f; return Task.CompletedTask; }
        public Task<StoredFile?> OpenAsync(string s, string p, CancellationToken ct)
        {
            var f = Sites.GetValueOrDefault(s)?.FirstOrDefault(x => x.Path == p);
            return Task.FromResult(f is null ? null : new StoredFile(new MemoryStream(f.Content), "text/html", f.Content.Length, Now));
        }
    }

    private readonly FakeBusinesses repo = new();
    private readonly MemoryStorage storage = new();
    private readonly MemoryImages images = new();
    private readonly Guid ownerId = Guid.NewGuid();
    private readonly Business shop;

    public SiteHandlerTests()
    {
        shop = Business.Register("Shop", "shop1", Guid.NewGuid(), "Area", "", [], SiteSource.Template, HostingMode.Hosted, null, Now);
        shop.AssignOwner(ownerId);
        repo.Items.Add(shop);
    }

    private static SiteContent Content() => new("Shop", "Tag", null, null, null, null, null, null, null, null, null);

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private static SiteContent WithPhoto(string url) =>
        Content() with { Products = [new ProductItem("Oud", null, null, url)] };

    private Task<Result<string>> Upload(byte[] bytes, Guid user) =>
        new UploadImageHandler(repo, images).HandleAsync(shop.Id, bytes, new CurrentUser(user, UserRole.Owner), default);

    [Fact]
    public async Task An_uploaded_photo_is_published_with_the_site()
    {
        var path = (await Upload(Jpeg, ownerId)).Value!;
        var h = new ApplyTemplateHandler(repo, storage, images, new FixedClock(Now), new FakeUow());
        var r = await h.HandleAsync(shop.Id, "perfume-1", WithPhoto(path), new CurrentUser(ownerId, UserRole.Owner), default);
        Assert.True(r.IsSuccess);
        Assert.Contains(storage.Sites[shop.Subdomain], f => f.Path == path && f.Content.SequenceEqual(Jpeg));
    }

    [Theory]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'><script/></svg>")]
    [InlineData("<html></html>")]
    [InlineData("")]
    public async Task Only_real_photos_are_accepted(string body)
    {
        var r = await Upload(System.Text.Encoding.UTF8.GetBytes(body), ownerId);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Empty(images.Items);
    }

    [Fact]
    public async Task Photos_are_limited_in_size_and_to_people_who_manage_the_shop()
    {
        var big = new byte[SiteImages.MaxBytes + 1];
        Jpeg.CopyTo(big, 0);
        Assert.Equal(ErrorKind.Validation, (await Upload(big, ownerId)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await Upload(Jpeg, Guid.NewGuid())).Error!.Kind);
        Assert.Empty(images.Items);
    }

    [Fact]
    public async Task Preview_shows_the_photo_inline_and_saves_nothing()
    {
        var path = (await Upload(Jpeg, ownerId)).Value!;
        var content = Content() with { Products = [new ProductItem("Oud", null, null, path), new ProductItem("", null, null, null)] };
        var r = await new PreviewTemplateHandler(repo, images)
            .HandleAsync(shop.Id, "perfume-1", content, new CurrentUser(ownerId, UserRole.Owner), default);
        Assert.Contains("data:image/jpeg;base64,", r.Value);
        Assert.Contains("<style>", r.Value);
        Assert.Empty(storage.Sites);
    }

    [Fact]
    public async Task Preview_is_only_for_people_who_manage_the_shop()
    {
        var r = await new PreviewTemplateHandler(repo, images)
            .HandleAsync(shop.Id, "perfume-1", Content(), new CurrentUser(Guid.NewGuid(), UserRole.Owner), default);
        Assert.Equal(ErrorKind.Forbidden, r.Error!.Kind);
    }

    [Theory]
    [InlineData("images/../../secret.txt")]
    [InlineData("images/0123456789abcdef0123456789abcdef.jpg")]
    public async Task Bad_or_missing_photo_paths_stop_the_save(string url)
    {
        var h = new ApplyTemplateHandler(repo, storage, images, new FixedClock(Now), new FakeUow());
        var r = await h.HandleAsync(shop.Id, "perfume-1", WithPhoto(url), new CurrentUser(ownerId, UserRole.Owner), default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Empty(storage.Sites);
    }

    [Fact]
    public async Task Owner_can_apply_template_and_site_is_stored()
    {
        var h = new ApplyTemplateHandler(repo, storage, images, new FixedClock(Now), new FakeUow());
        var r = await h.HandleAsync(shop.Id, "perfume-1", Content(), new(ownerId, UserRole.Owner), default);
        Assert.True(r.IsSuccess);
        Assert.Contains(storage.Sites["shop1"], f => f.Path == "index.html");
        Assert.Equal("perfume-1", shop.TemplateId);
    }

    [Fact]
    public async Task Other_owner_is_forbidden_but_staff_is_allowed()
    {
        var h = new ApplyTemplateHandler(repo, storage, images, new FixedClock(Now), new FakeUow());
        var other = await h.HandleAsync(shop.Id, "perfume-1", Content(), new(Guid.NewGuid(), UserRole.Owner), default);
        Assert.Equal(ErrorKind.Forbidden, other.Error!.Kind);
        var staff = await h.HandleAsync(shop.Id, "perfume-1", Content(), new(Guid.NewGuid(), UserRole.Manager), default);
        Assert.True(staff.IsSuccess);
    }

    [Fact]
    public async Task Admin_can_republish_existing_template_sites_without_changing_them()
    {
        var apply = new ApplyTemplateHandler(repo, storage, images, new FixedClock(Now), new FakeUow());
        await apply.HandleAsync(shop.Id, "perfume-1", Content(), new(ownerId, UserRole.Owner), default);
        var saved = shop.SiteContentJson;
        repo.Listed = [new(shop.Id, shop.Name, shop.Subdomain, "Active", null, "Template", "perfume-1", "Hosted", "perfume")];
        storage.Sites.Clear();
        var refresh = new RefreshTemplateSitesHandler(repo, storage, images);

        Assert.Equal(ErrorKind.Forbidden, (await refresh.HandleAsync(new(Guid.NewGuid(), UserRole.Manager), default)).Error!.Kind);
        Assert.Empty(storage.Sites);

        var r = await refresh.HandleAsync(new(Guid.NewGuid(), UserRole.Admin), default);
        Assert.Equal(1, r.Value!.Updated);
        Assert.Contains(storage.Sites["shop1"], f => f.Path == "index.html");
        Assert.Equal(saved, shop.SiteContentJson);
    }

    [Fact]
    public async Task Unknown_template_is_a_validation_error()
    {
        var h = new ApplyTemplateHandler(repo, storage, images, new FixedClock(Now), new FakeUow());
        var r = await h.HandleAsync(shop.Id, "nope", Content(), new(ownerId, UserRole.Owner), default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
    }

    [Fact]
    public async Task Upload_stores_files_and_marks_site_as_uploaded()
    {
        var zip = new MemoryStream();
        using (var z = new ZipArchive(zip, ZipArchiveMode.Create, true))
            using (var w = new StreamWriter(z.CreateEntry("index.html").Open())) w.Write("<h1>x</h1>");
        zip.Position = 0;
        var h = new UploadSiteHandler(repo, storage, new FixedClock(Now), new FakeUow());
        var r = await h.HandleAsync(shop.Id, zip, new(ownerId, UserRole.Owner), default);
        Assert.True(r.IsSuccess);
        Assert.Equal(SiteSource.Upload, shop.SiteSource);
    }

    [Fact]
    public async Task Site_is_served_only_while_business_is_live()
    {
        var apply = new ApplyTemplateHandler(repo, storage, images, new FixedClock(Now), new FakeUow());
        await apply.HandleAsync(shop.Id, "perfume-1", Content(), new(ownerId, UserRole.Owner), default);
        var serve = new ServeSiteHandler(repo, storage, new FixedClock(Now));

        Assert.Null(await serve.HandleAsync("shop1", null, "", default));          // not paid yet
        shop.RecordAnnualPayment(Now);
        Assert.NotNull(await serve.HandleAsync("shop1", null, "", default));       // live, serves index.html
        Assert.Null(await serve.HandleAsync("shop1", null, "missing.html", default));
        Assert.Null(await serve.HandleAsync("other", null, "", default));
    }
}
