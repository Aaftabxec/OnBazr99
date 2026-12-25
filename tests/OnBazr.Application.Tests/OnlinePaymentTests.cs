using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public sealed class FakePayments : IPaymentRepository
{
    public List<Payment> Items = [];
    public Task AddAsync(Payment p, CancellationToken ct) { Items.Add(p); return Task.CompletedTask; }
    public Task<Payment?> GetByOrderIdAsync(string id, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(p => p.ProviderOrderId == id));
    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(p => p.Id == id));
    public Task<IReadOnlyList<Payment>> ListPaidForBusinessAsync(Guid businessId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Payment>>(Items.Where(p => p.BusinessId == businessId && p.IsPaid).ToList());
}

public sealed class FakeGateway : IPaymentGateway
{
    public bool Enabled = true;
    public bool Paid = true;
    public long PaidPaise = -1;          // -1 = pay in full
    public bool Down;
    public bool IsEnabled => Enabled;
    public string ProviderName => "fake";
    public string PublicKey => "key_test";
    private readonly Dictionary<string, long> orders = [];
    public Task<GatewayOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct)
    {
        if (Down) throw new HttpRequestException("down");
        var id = "order_" + (orders.Count + 1);
        orders[id] = amountPaise;
        return Task.FromResult(new GatewayOrder(id, amountPaise));
    }
    public Task<GatewayOrderStatus> GetOrderAsync(string orderId, CancellationToken ct)
    {
        if (Down) throw new HttpRequestException("down");
        var amount = orders[orderId];
        return Task.FromResult(new GatewayOrderStatus(orderId, amount, Paid ? (PaidPaise < 0 ? amount : PaidPaise) : 0, Paid, Paid ? "pay_1" : null));
    }
}

public class OnlinePaymentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeBusinesses businesses = new();
    private readonly FakePayments payments = new();
    private readonly FakeGateway gateway = new();
    private readonly FakeUow uow = new();
    private readonly FixedClock clock = new(Now);
    private readonly AnnualFee fee = new();
    private readonly Business shop;
    private readonly User owner = User.RegisterSelf("owner@shop.test", "Owner", Now);
    private readonly User stranger = User.RegisterSelf("stranger@shop.test", "Stranger", Now);

    public OnlinePaymentTests()
    {
        shop = NewShop("Lakhani Perfumes", "lakhani");
        businesses.Items.Add(shop);
    }

    private Business NewShop(string name, string sub)
    {
        var b = Business.Register(name, sub, Guid.NewGuid(), "Khade Bazaar", "Attar", ["attar"],
            SiteSource.Template, HostingMode.Hosted, null, Now);
        b.AssignOwner(owner.Id);
        return b;
    }

    private CurrentUser Owner => new(owner.Id, UserRole.Owner);
    private CurrentUser Stranger => new(stranger.Id, UserRole.Owner);
    private StartOnlinePaymentHandler Start() => new(businesses, payments, gateway, fee, clock, uow);
    private ConfirmOnlinePaymentHandler Confirm() => new(businesses, payments, gateway, clock, uow);

    [Fact]
    public void The_fee_is_5000_plus_18_percent_gst_in_paise()
    {
        Assert.Equal(90_000, fee.GstPaise);
        Assert.Equal(590_000, fee.TotalPaise);
    }

    [Fact]
    public async Task The_owner_pays_and_the_shop_goes_live_for_a_year()
    {
        var order = await Start().HandleAsync(shop.Id, Owner, default);
        Assert.True(order.IsSuccess);
        Assert.Equal(590_000, order.Value!.AmountPaise);
        Assert.False(shop.IsLive(Now));

        var done = await Confirm().HandleAsync(shop.Id, order.Value.OrderId, Owner, default);
        Assert.True(done.IsSuccess);
        Assert.True(shop.IsLive(Now));
        Assert.Equal(BusinessStatus.Active, shop.Status);
        Assert.True(payments.Items.Single().IsPaid);
    }

    [Fact]
    public async Task Confirming_twice_does_not_add_a_second_year()
    {
        var order = (await Start().HandleAsync(shop.Id, Owner, default)).Value!;
        var first = await Confirm().HandleAsync(shop.Id, order.OrderId, Owner, default);
        var second = await Confirm().HandleAsync(shop.Id, order.OrderId, Owner, default);
        Assert.True(second.IsSuccess);
        Assert.Equal(first.Value!.PaidUntil, second.Value!.PaidUntil);
    }

    [Fact]
    public async Task Nothing_happens_until_the_provider_says_the_order_is_paid()
    {
        var order = (await Start().HandleAsync(shop.Id, Owner, default)).Value!;
        gateway.Paid = false;
        var r = await Confirm().HandleAsync(shop.Id, order.OrderId, Owner, default);
        Assert.False(r.IsSuccess);
        Assert.False(shop.IsLive(Now));
        Assert.False(payments.Items.Single().IsPaid);
    }

    [Fact]
    public async Task A_part_payment_does_not_make_the_shop_live()
    {
        var order = (await Start().HandleAsync(shop.Id, Owner, default)).Value!;
        gateway.PaidPaise = 100;
        Assert.False((await Confirm().HandleAsync(shop.Id, order.OrderId, Owner, default)).IsSuccess);
        Assert.False(shop.IsLive(Now));
    }

    [Fact]
    public async Task An_order_that_was_never_made_here_is_refused()
    {
        var r = await Confirm().HandleAsync(shop.Id, "order_made_up", Owner, default);
        Assert.Equal(ErrorKind.NotFound, r.Error!.Kind);
        Assert.False(shop.IsLive(Now));
    }

    [Fact]
    public async Task A_paid_order_for_one_shop_cannot_be_used_for_another()
    {
        var other = NewShop("Other", "other");
        businesses.Items.Add(other);
        var order = (await Start().HandleAsync(shop.Id, Owner, default)).Value!;
        var r = await Confirm().HandleAsync(other.Id, order.OrderId, Owner, default);
        Assert.False(r.IsSuccess);
        Assert.False(other.IsLive(Now));
    }

    [Fact]
    public async Task Only_the_owner_or_staff_can_pay()
    {
        Assert.Equal(ErrorKind.Forbidden, (await Start().HandleAsync(shop.Id, Stranger, default)).Error!.Kind);
        Assert.True((await Start().HandleAsync(shop.Id, new CurrentUser(Guid.NewGuid(), UserRole.Admin), default)).IsSuccess);
    }

    [Fact]
    public async Task The_webhook_makes_the_shop_live_with_nobody_signed_in()
    {
        var order = (await Start().HandleAsync(shop.Id, Owner, default)).Value!;
        var r = await Confirm().HandleWebhookAsync(order.OrderId, default);   // the owner never came back to confirm
        Assert.True(r.IsSuccess);
        Assert.True(shop.IsLive(Now));
        // Razorpay may send the same event twice, and the owner may confirm as well.
        Assert.True((await Confirm().HandleWebhookAsync(order.OrderId, default)).IsSuccess);
        Assert.True((await Confirm().HandleAsync(shop.Id, order.OrderId, Owner, default)).IsSuccess);
        Assert.Equal(r.Value!.PaidUntil, shop.PaidUntil);
    }

    [Fact]
    public async Task The_webhook_trusts_the_provider_not_the_message()
    {
        var order = (await Start().HandleAsync(shop.Id, Owner, default)).Value!;
        gateway.Paid = false;   // the message claims success, but the provider says unpaid
        Assert.False((await Confirm().HandleWebhookAsync(order.OrderId, default)).IsSuccess);
        Assert.False(shop.IsLive(Now));
        Assert.Equal(ErrorKind.NotFound, (await Confirm().HandleWebhookAsync("order_unknown", default)).Error!.Kind);
    }

    [Fact]
    public void Webhook_signatures_must_match_the_body_and_the_secret()
    {
        var body = System.Text.Encoding.UTF8.GetBytes("{\"event\":\"payment.captured\"}");
        var good = Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes("whsec"), body)).ToLowerInvariant();
        Assert.True(WebhookSignature.IsValid("whsec", body, good));
        Assert.False(WebhookSignature.IsValid("other", body, good));
        Assert.False(WebhookSignature.IsValid("whsec", System.Text.Encoding.UTF8.GetBytes("{}"), good));
        Assert.False(WebhookSignature.IsValid("whsec", body, null));
        Assert.False(WebhookSignature.IsValid("whsec", body, ""));
        Assert.False(WebhookSignature.IsValid("", body, good));
    }

    [Fact]
    public async Task Nothing_can_be_paid_when_online_payment_is_not_set_up()
    {
        gateway.Enabled = false;
        var r = await Start().HandleAsync(shop.Id, Owner, default);
        Assert.False(r.IsSuccess);
        Assert.Empty(payments.Items);
    }

    [Fact]
    public async Task A_provider_outage_gives_a_friendly_error_and_changes_nothing()
    {
        gateway.Down = true;
        var r = await Start().HandleAsync(shop.Id, Owner, default);
        Assert.False(r.IsSuccess);
        Assert.Empty(payments.Items);
    }
}
