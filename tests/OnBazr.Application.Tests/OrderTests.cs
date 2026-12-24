using System.Text;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Application.Sites;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public sealed class FakeOrders : IOrderRepository
{
    public List<Order> Items = [];
    public Task AddAsync(Order o, CancellationToken ct) { Items.Add(o); return Task.CompletedTask; }
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(o => o.Id == id));
    public Task<IReadOnlyList<Order>> ListForBusinessAsync(Guid businessId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Order>>(Items.Where(o => o.BusinessId == businessId).ToList());
}

public sealed class FakeAlerts : IOrderAlerts
{
    public List<(IReadOnlyList<string> Emails, string Shop, OrderAlert Order)> Sent = [];
    public bool Explode;
    public void Send(IReadOnlyList<string> emails, string shopName, Guid businessId, OrderAlert order)
    {
        if (Explode) throw new InvalidOperationException("boom");
        Sent.Add((emails, shopName, order));
    }
}

public class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeBusinesses businesses = new();
    private readonly FakeOrders orders = new();
    private readonly FakeUsers users = new();
    private readonly FakeAlerts alerts = new();
    private readonly OrderLimiter limiter = new();
    private readonly FakeUow uow = new();
    private readonly FixedClock clock = new(Now);
    private readonly User owner = User.RegisterSelf("owner@shop.test", "Owner", Now);
    private readonly User stranger = User.RegisterSelf("stranger@shop.test", "Stranger", Now);
    private Business shop = null!;

    private static SiteContent Content(bool? accept = null) => new(
        "Noor Boutique", null, null, null, "+91 98765 43210", null, null, null, null, null,
        [new ProductItem("Silk saree", "Rs 4,500", null, null, "Sarees"), new ProductItem("Cotton kurta", "Rs 900", null, null),
         new ProductItem("Gift card", "ask us", null, null)], accept);

    public OrderTests()
    {
        users.Items.AddRange([owner, stranger]);
        shop = NewShop("noor", paid: true, Content());
    }

    private Business NewShop(string sub, bool paid, SiteContent? content)
    {
        var b = Business.Register("Noor Boutique", sub, Guid.NewGuid(), "Camp", "Ethnic", ["saree"], SiteSource.Template, HostingMode.Hosted, null, Now);
        b.AssignOwner(owner.Id);
        if (content is not null) b.ApplyTemplate("fashion-1", content.ToJson(), Now);
        if (paid) b.RecordAnnualPayment(Now);
        businesses.Items.Add(b);
        return b;
    }

    private PlaceOrderHandler Place() => new(businesses, orders, users, alerts, limiter, clock, uow);

    [Fact]
    public async Task The_owner_and_team_are_told_about_a_new_order_once_each()
    {
        var teammate = User.RegisterSelf("teammate@shop.test", "Team", Now);
        var gone = User.RegisterSelf("gone@shop.test", "Gone", Now);
        gone.Deactivate();
        users.Items.AddRange([teammate, gone]);
        shop.AddMember(teammate.Id, Now);
        shop.AddMember(gone.Id, Now);

        var r = await Place().HandleAsync(Cmd(items: [new("Silk saree", 2)]), default);
        Assert.True(r.IsSuccess);
        var sent = Assert.Single(alerts.Sent);
        Assert.Equal(["owner@shop.test", "teammate@shop.test"], sent.Emails);   // not the deactivated login, owner not repeated
        Assert.Equal(r.Value!.Reference, sent.Order.Reference);
        Assert.Equal("Asha", sent.Order.CustomerName);
        Assert.Equal("2 x Silk saree (Rs 4,500)", Assert.Single(sent.Order.Lines));
    }

    [Fact]
    public async Task A_failed_alert_never_loses_the_order()
    {
        alerts.Explode = true;
        var r = await Place().HandleAsync(Cmd(), default);
        Assert.True(r.IsSuccess);
        Assert.Single(orders.Items);
        Assert.True(uow.Saves > 0);
    }

    [Fact]
    public async Task Refused_orders_send_no_alert()
    {
        await Place().HandleAsync(Cmd(items: [new("Free car", 1)]), default);
        await Place().HandleAsync(Cmd("nobody"), default);
        Assert.Empty(alerts.Sent);
    }
    private static PlaceOrderCommand Cmd(string sub = "noor", params OrderItemInput[] items) =>
        new(sub, "Asha", "98765 11111", "Camp, Belagavi", null, items.Length > 0 ? items : [new OrderItemInput("Silk saree", 2)]);

    [Fact]
    public async Task A_visitor_can_order_without_signing_in_and_the_total_comes_from_the_shops_prices()
    {
        var r = await Place().HandleAsync(Cmd(items: [new("silk SAREE", 2), new("Cotton kurta", 1)]), default);
        Assert.True(r.IsSuccess);
        Assert.Equal(9_00_000 + 90_000, r.Value!.TotalPaise);   // 2 x 4,500 + 900 rupees, in paise
        var o = orders.Items.Single();
        Assert.Equal(OrderStatus.New, o.Status);
        Assert.Equal(["Silk saree", "Cotton kurta"], o.Lines.Select(l => l.Name));
    }

    [Fact]
    public async Task The_total_is_left_out_when_a_price_cannot_be_read()
    {
        var r = await Place().HandleAsync(Cmd(items: [new("Gift card", 1), new("Cotton kurta", 1)]), default);
        Assert.True(r.IsSuccess);
        Assert.Null(r.Value!.TotalPaise);
    }

    [Fact]
    public async Task Products_the_shop_does_not_sell_are_refused()
    {
        var r = await Place().HandleAsync(Cmd(items: [new("Free iPhone", 1)]), default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Empty(orders.Items);
    }

    [Fact]
    public async Task The_same_product_twice_becomes_one_line()
    {
        var r = await Place().HandleAsync(Cmd(items: [new("Silk saree", 1), new("Silk saree", 3)]), default);
        Assert.True(r.IsSuccess);
        Assert.Equal(4, orders.Items.Single().Lines.Single().Quantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(21)]
    public async Task Quantities_must_be_sensible(int qty)
    {
        var r = await Place().HandleAsync(Cmd(items: [new("Silk saree", qty)]), default);
        Assert.False(r.IsSuccess);
        Assert.Empty(orders.Items);
    }

    [Theory]
    [InlineData("", "98765 11111")]
    [InlineData("Asha", "")]
    [InlineData("Asha", "12345")]
    [InlineData("Asha", "call me maybe")]
    public async Task A_name_and_a_real_phone_number_are_required(string name, string phone)
    {
        var r = await Place().HandleAsync(Cmd() with { Name = name, Phone = phone }, default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
    }

    [Fact]
    public async Task An_empty_cart_is_refused()
    {
        Assert.False((await Place().HandleAsync(Cmd() with { Items = [] }, default)).IsSuccess);
        Assert.False((await Place().HandleAsync(Cmd() with { Items = null }, default)).IsSuccess);
    }

    [Fact]
    public async Task Unpaid_unknown_and_switched_off_shops_take_no_orders()
    {
        NewShop("unpaid", paid: false, Content());
        NewShop("nosite", paid: true, null);
        NewShop("off", paid: true, Content(accept: false));
        foreach (var sub in new[] { "unpaid", "nosite", "off", "nobody" })
            Assert.Equal(ErrorKind.NotFound, (await Place().HandleAsync(Cmd(sub), default)).Error!.Kind);
        Assert.Empty(orders.Items);
    }

    [Fact]
    public async Task One_phone_number_cannot_flood_a_shop()
    {
        for (var i = 0; i < OrderLimiter.PerPhonePerShopPerHour; i++)
            Assert.True((await Place().HandleAsync(Cmd(), default)).IsSuccess);
        var r = await Place().HandleAsync(Cmd(), default);
        Assert.Equal(ErrorKind.Conflict, r.Error!.Kind);
        Assert.Equal(OrderLimiter.PerPhonePerShopPerHour, orders.Items.Count);
        // A different customer is still served.
        Assert.True((await Place().HandleAsync(Cmd() with { Phone = "91234 56789" }, default)).IsSuccess);
    }

    [Fact]
    public async Task Only_the_shops_own_people_can_see_and_manage_orders()
    {
        await Place().HandleAsync(Cmd(), default);
        var list = new ListOrdersHandler(businesses, orders);
        Assert.Single((await list.HandleAsync(shop.Id, new CurrentUser(owner.Id, UserRole.Owner), default)).Value!);
        Assert.Single((await list.HandleAsync(shop.Id, new CurrentUser(Guid.NewGuid(), UserRole.Manager), default)).Value!);
        Assert.Equal(ErrorKind.Forbidden, (await list.HandleAsync(shop.Id, new CurrentUser(stranger.Id, UserRole.Owner), default)).Error!.Kind);
    }

    [Fact]
    public async Task An_order_moves_from_new_to_confirmed_to_completed_and_no_further()
    {
        await Place().HandleAsync(Cmd(), default);
        var o = orders.Items.Single();
        var set = new SetOrderStatusHandler(businesses, orders, clock, uow);
        var me = new CurrentUser(owner.Id, UserRole.Owner);
        Assert.False((await set.HandleAsync(shop.Id, o.Id, new("Completed"), me, default)).IsSuccess);   // cannot skip confirming
        Assert.True((await set.HandleAsync(shop.Id, o.Id, new("Confirmed"), me, default)).IsSuccess);
        Assert.True((await set.HandleAsync(shop.Id, o.Id, new("completed"), me, default)).IsSuccess);
        Assert.Equal(ErrorKind.Conflict, (await set.HandleAsync(shop.Id, o.Id, new("Cancelled"), me, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await set.HandleAsync(shop.Id, o.Id, new("Banana"), me, default)).Error!.Kind);
    }

    [Fact]
    public async Task A_shop_cannot_touch_another_shops_order()
    {
        await Place().HandleAsync(Cmd(), default);
        var other = NewShop("other", paid: true, Content());   // same owner, different shop
        var set = new SetOrderStatusHandler(businesses, orders, clock, uow);
        var r = await set.HandleAsync(other.Id, orders.Items.Single().Id, new("Confirmed"), new CurrentUser(owner.Id, UserRole.Owner), default);
        Assert.Equal(ErrorKind.NotFound, r.Error!.Kind);
        Assert.Equal(OrderStatus.New, orders.Items.Single().Status);
    }

    [Theory]
    [InlineData("Rs 1,200", 120_000)]
    [InlineData("₹ 500", 50_000)]
    [InlineData("99.50", 9_950)]
    [InlineData("from 250", 25_000)]
    public void Prices_written_in_the_usual_ways_are_understood(string text, long paise) => Assert.Equal(paise, PriceText.ToPaise(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ask us")]
    [InlineData("500 or 800")]
    [InlineData("0")]
    public void Unclear_prices_are_not_guessed(string? text) => Assert.Null(PriceText.ToPaise(text));

    private static string Html(SiteContent c, string? shop = "noor") =>
        Encoding.UTF8.GetString(TemplateRenderer.Render(TemplateCatalog.All[0], c, orderShop: shop).Single(f => f.Path == "index.html").Content);

    [Fact]
    public void A_shop_page_with_products_gets_a_cart_and_buy_buttons()
    {
        var html = Html(Content());
        Assert.Contains("class=\"add\">Add to cart<", html);
        Assert.Contains("class=\"buynow\">Buy now<", html);
        Assert.Contains("id=\"cart-form\"", html);
        Assert.Contains("data-name=\"Silk saree\" data-price=\"Rs 4,500\"", html);
        Assert.Contains("var SHOP=\"noor\",WA=\"919876543210\"", html);
        Assert.Contains("/api/sites/", html);
    }

    [Fact]
    public void The_cart_is_left_out_when_orders_are_off_there_are_no_products_or_it_is_not_a_hosted_render()
    {
        Assert.DoesNotContain("cart-form", Html(Content(accept: false)));
        Assert.DoesNotContain("cart-form", Html(Content() with { Products = [] }));
        Assert.DoesNotContain("cart-form", Html(Content(), shop: null));
    }

    [Fact]
    public void Product_names_cannot_break_out_of_the_cart_markup()
    {
        var evil = Content() with { Products = [new ProductItem("\"><script>alert(1)</script>", "Rs 1\" onmouseover=\"x", null, null)] };
        var html = Html(evil);
        Assert.DoesNotContain("<script>alert(1)", html);
        Assert.DoesNotContain("onmouseover=\"x\"", html);
    }

    [Fact]
    public void Content_saved_before_orders_existed_counts_as_orders_on_and_does_not_save_the_helper_property()
    {
        var old = SiteContent.FromJson("{\"shopName\":\"Old\",\"products\":[{\"name\":\"A\"}]}")!;
        Assert.True(old.OrdersOn);
        Assert.DoesNotContain("ordersOn", Content().ToJson());
        Assert.False(SiteContent.FromJson(Content(accept: false).ToJson())!.OrdersOn);
    }
}
