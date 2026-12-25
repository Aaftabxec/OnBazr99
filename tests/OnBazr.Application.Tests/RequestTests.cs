using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public sealed class FakeRequests : IBusinessRequestRepository
{
    public List<BusinessRequest> Items = [];
    public Task AddAsync(BusinessRequest r, CancellationToken ct) { Items.Add(r); return Task.CompletedTask; }
    public Task<BusinessRequest?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(r => r.Id == id));
    public Task<IReadOnlyList<BusinessRequest>> ListForUserAsync(Guid userId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<BusinessRequest>>(Items.Where(r => r.RequesterUserId == userId).ToList());
    public Task<IReadOnlyList<BusinessRequest>> ListAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<BusinessRequest>>(Items);
    public Task<int> CountOpenForUserAsync(Guid userId, CancellationToken ct) =>
        Task.FromResult(Items.Count(r => r.RequesterUserId == userId && r.IsOpen));
    public Task<bool> OpenSubdomainExistsAsync(string s, CancellationToken ct) => Task.FromResult(Items.Any(r => r.IsOpen && r.Subdomain == s));
}

public class RequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeRequests requests = new();
    private readonly FakeBusinesses businesses = new();
    private readonly FakeCategories categories = new();
    private readonly FakeUsers users = new();
    private readonly FakeUow uow = new();
    private readonly FixedClock clock = new(Now);
    private readonly Category perfume = Category.Create("perfume", "Perfume and fragrance");
    private readonly User asker = User.RegisterSelf("asker@shop.test", "Asha", Now);
    private readonly User admin = User.Create("admin@onbazr.test", "Admin", UserRole.Admin, Now);

    public RequestTests()
    {
        categories.Items.Add(perfume);
        users.Items.AddRange([asker, admin]);
    }

    private CurrentUser Asker => new(asker.Id, UserRole.Owner);
    private CurrentUser Staff => new(admin.Id, UserRole.Admin);

    private SubmitRequestCommand Cmd(string sub = "lakhani", HostingMode mode = HostingMode.Hosted, string? url = null) =>
        new("Lakhani Perfumes", sub, perfume.Id, "Khade Bazaar", "Attar and oud", mode, url, "Please list us");

    private SubmitRequestHandler Submit() => new(requests, businesses, categories, clock, uow);
    private ApproveRequestHandler Approve() => new(requests, businesses, categories, users, clock, uow);
    private RejectRequestHandler Reject() => new(requests, users, clock, uow);

    [Fact]
    public async Task Anyone_signed_in_can_ask_and_nothing_goes_live()
    {
        var r = await Submit().HandleAsync(Cmd(), Asker, default);
        Assert.True(r.IsSuccess);
        Assert.Equal("Submitted", r.Value!.Status);
        Assert.Empty(businesses.Items);
        Assert.Single(requests.Items);
    }

    [Fact]
    public async Task A_bad_request_is_refused_and_not_saved()
    {
        Assert.Equal(ErrorKind.Validation, (await Submit().HandleAsync(Cmd() with { Name = " " }, Asker, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await Submit().HandleAsync(Cmd() with { CategoryId = Guid.NewGuid() }, Asker, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await Submit().HandleAsync(Cmd("Bad Sub!"), Asker, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await Submit().HandleAsync(Cmd(mode: HostingMode.ListingOnly, url: "nonsense"), Asker, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await Submit().HandleAsync(Cmd() with { Message = new string('x', 501) }, Asker, default)).Error!.Kind);
        Assert.Empty(requests.Items);
    }

    [Fact]
    public async Task The_web_address_must_be_free_among_shops_and_waiting_requests()
    {
        Assert.True((await Submit().HandleAsync(Cmd("one"), Asker, default)).IsSuccess);
        var other = new CurrentUser(Guid.NewGuid(), UserRole.Owner);
        Assert.Equal(ErrorKind.Conflict, (await Submit().HandleAsync(Cmd("one"), other, default)).Error!.Kind);

        businesses.Items.Add(Business.Register("Old", "taken", perfume.Id, "Area", "", [], SiteSource.Template, HostingMode.Hosted, null, Now));
        Assert.Equal(ErrorKind.Conflict, (await Submit().HandleAsync(Cmd("taken"), other, default)).Error!.Kind);
    }

    [Fact]
    public async Task One_person_can_have_only_a_few_requests_waiting()
    {
        for (var i = 0; i < BusinessRequest.MaxOpenPerUser; i++)
            Assert.True((await Submit().HandleAsync(Cmd($"shop{i}"), Asker, default)).IsSuccess);
        Assert.Equal(ErrorKind.Validation, (await Submit().HandleAsync(Cmd("one-too-many"), Asker, default)).Error!.Kind);
    }

    [Fact]
    public async Task Approving_creates_the_shop_waiting_for_payment_with_the_asker_as_owner()
    {
        var id = (await Submit().HandleAsync(Cmd(), Asker, default)).Value!.Id;

        var r = await Approve().HandleAsync(id, new("Pay Rs 5,000 + GST by UPI to 12345."), Staff, default);

        Assert.True(r.IsSuccess);
        Assert.Equal("Approved", r.Value!.Status);
        Assert.Equal("Pay Rs 5,000 + GST by UPI to 12345.", r.Value.ReviewNote);
        var shop = Assert.Single(businesses.Items);
        Assert.Equal(r.Value.BusinessId, shop.Id);
        Assert.Equal(asker.Id, shop.OwnerUserId);
        Assert.Equal(BusinessStatus.Pending, shop.Status);
        Assert.False(shop.IsLive(Now));
        Assert.True(shop.CanBeManagedBy(asker.Id, isStaff: false));
        Assert.Equal("asker@shop.test", r.Value.RequesterEmail);
    }

    [Fact]
    public async Task An_approved_shop_starts_with_keywords_from_its_name_and_tagline_so_search_can_find_it()
    {
        var id = (await Submit().HandleAsync(Cmd(), Asker, default)).Value!.Id;
        await Approve().HandleAsync(id, new(null), Staff, default);
        var keywords = businesses.Items.Single().Keywords;
        Assert.Contains("lakhani", keywords);
        Assert.Contains("perfumes", keywords);
        Assert.Contains("attar", keywords);
        Assert.Contains("oud", keywords);
        Assert.Equal(keywords.Distinct().Count(), keywords.Count);
    }

    [Fact]
    public async Task Recording_the_payment_is_what_makes_an_approved_shop_live()
    {
        var id = (await Submit().HandleAsync(Cmd(), Asker, default)).Value!.Id;
        await Approve().HandleAsync(id, new(null), Staff, default);
        var shop = businesses.Items.Single();

        var paid = await new RecordPaymentHandler(businesses, new FakePayments(), new AnnualFee(), clock, uow).HandleAsync(shop.Id, Staff, default);

        Assert.True(paid.IsSuccess);
        Assert.True(shop.IsLive(Now));
        Assert.Equal(BusinessStatus.Active, shop.Status);
    }

    [Fact]
    public async Task A_listing_only_request_becomes_a_listing_only_shop()
    {
        var id = (await Submit().HandleAsync(Cmd(mode: HostingMode.ListingOnly, url: "https://lakhani.example"), Asker, default)).Value!.Id;
        await Approve().HandleAsync(id, new(null), Staff, default);
        var shop = businesses.Items.Single();
        Assert.Equal(HostingMode.ListingOnly, shop.HostingMode);
        Assert.Equal(SiteSource.External, shop.SiteSource);
        Assert.Equal("https://lakhani.example/", shop.ExternalUrl);
    }

    [Fact]
    public async Task Only_staff_review_and_only_once()
    {
        var id = (await Submit().HandleAsync(Cmd(), Asker, default)).Value!.Id;
        Assert.Equal(ErrorKind.Forbidden, (await Approve().HandleAsync(id, new(null), Asker, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await Reject().HandleAsync(id, new("no"), Asker, default)).Error!.Kind);
        Assert.Empty(businesses.Items);

        Assert.True((await Approve().HandleAsync(id, new(null), Staff, default)).IsSuccess);
        Assert.Equal(ErrorKind.Conflict, (await Approve().HandleAsync(id, new(null), Staff, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Conflict, (await Reject().HandleAsync(id, new("late"), Staff, default)).Error!.Kind);
        Assert.Single(businesses.Items);
    }

    [Fact]
    public async Task Rejecting_needs_a_reason_and_creates_nothing()
    {
        var id = (await Submit().HandleAsync(Cmd(), Asker, default)).Value!.Id;
        Assert.Equal(ErrorKind.Validation, (await Reject().HandleAsync(id, new("  "), Staff, default)).Error!.Kind);

        var r = await Reject().HandleAsync(id, new("Please add your shop address."), Staff, default);
        Assert.True(r.IsSuccess);
        Assert.Equal("Rejected", r.Value!.Status);
        Assert.Equal("Please add your shop address.", r.Value.ReviewNote);
        Assert.Empty(businesses.Items);
        // A rejected request frees the address and the person's quota.
        Assert.True((await Submit().HandleAsync(Cmd(), Asker, default)).IsSuccess);
    }

    [Fact]
    public async Task Approval_fails_cleanly_if_the_address_was_taken_meanwhile()
    {
        var id = (await Submit().HandleAsync(Cmd(), Asker, default)).Value!.Id;
        businesses.Items.Add(Business.Register("Sneaky", "lakhani", perfume.Id, "Area", "", [], SiteSource.Template, HostingMode.Hosted, null, Now));
        var r = await Approve().HandleAsync(id, new(null), Staff, default);
        Assert.Equal(ErrorKind.Conflict, r.Error!.Kind);
        Assert.True(requests.Items.Single().IsOpen);
    }

    [Fact]
    public async Task People_see_only_their_own_requests_and_staff_see_all_with_who_asked()
    {
        await Submit().HandleAsync(Cmd("mine"), Asker, default);
        var stranger = User.RegisterSelf("other@shop.test", "Other", Now);
        users.Items.Add(stranger);
        await Submit().HandleAsync(Cmd("theirs"), new(stranger.Id, UserRole.Owner), default);

        var list = new ListRequestsHandler(requests, users);
        var mine = await list.HandleAsync(Asker, default);
        Assert.Equal("mine", Assert.Single(mine).Subdomain);
        Assert.Null(mine[0].RequesterEmail);

        var all = await list.HandleAsync(Staff, default);
        Assert.Equal(2, all.Count);
        Assert.Contains(all, r => r.RequesterEmail == "other@shop.test");
    }
}
