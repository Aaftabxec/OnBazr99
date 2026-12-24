using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class ListingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeBusinesses repo = new();
    private readonly FakeUow uow = new();
    private readonly Business shop;
    private readonly CurrentUser owner;
    private readonly CurrentUser stranger = new(Guid.NewGuid(), UserRole.Owner);
    private readonly CurrentUser staff = new(Guid.NewGuid(), UserRole.Manager);

    public ListingTests()
    {
        shop = Business.Register("Shop", "shop1", Guid.NewGuid(), "Camp", "Old tagline", ["attar"], SiteSource.Template, HostingMode.Hosted, null, Now);
        owner = new CurrentUser(Guid.NewGuid(), UserRole.Owner);
        shop.AssignOwner(owner.Id);
        repo.Items.Add(shop);
    }

    private static UpdateListingCommand Cmd(string area = "Khade Bazaar", string tagline = "New tagline",
        string[]? keywords = null, decimal? from = 100, decimal? to = 900) =>
        new(area, tagline, keywords ?? ["Oud", " attar ", "oud"], ["UPI", "Cash"], from, to);

    [Fact]
    public async Task Owner_can_update_their_listing_and_keywords_are_cleaned()
    {
        var r = await new UpdateListingHandler(repo, uow).HandleAsync(shop.Id, Cmd(), owner, default);
        Assert.True(r.IsSuccess);
        Assert.Equal("Khade Bazaar", shop.Area);
        Assert.Equal(["oud", "attar"], shop.Keywords);
        Assert.Equal(["UPI", "Cash"], shop.PaymentOptions);
        Assert.Equal(100m, shop.PriceFrom);
        Assert.Equal(1, uow.Saves);
    }

    [Fact]
    public async Task Staff_can_update_any_listing()
    {
        var r = await new UpdateListingHandler(repo, uow).HandleAsync(shop.Id, Cmd(), staff, default);
        Assert.True(r.IsSuccess);
    }

    [Fact]
    public async Task Another_owner_is_forbidden_and_nothing_changes()
    {
        var r = await new UpdateListingHandler(repo, uow).HandleAsync(shop.Id, Cmd(), stranger, default);
        Assert.Equal(ErrorKind.Forbidden, r.Error!.Kind);
        Assert.Equal("Camp", shop.Area);
        Assert.Equal(0, uow.Saves);
        var get = await new GetListingHandler(repo).HandleAsync(shop.Id, stranger, default);
        Assert.Equal(ErrorKind.Forbidden, get.Error!.Kind);
    }

    [Fact]
    public async Task Unknown_business_is_not_found()
    {
        var r = await new UpdateListingHandler(repo, uow).HandleAsync(Guid.NewGuid(), Cmd(), staff, default);
        Assert.Equal(ErrorKind.NotFound, r.Error!.Kind);
    }

    [Theory]
    [InlineData("", "t", 100, 200)]
    [InlineData("Camp", "t", 500, 100)]
    [InlineData("Camp", "t", -1, 100)]
    public async Task Invalid_input_is_rejected_without_saving(string area, string tagline, int from, int to)
    {
        var r = await new UpdateListingHandler(repo, uow).HandleAsync(shop.Id, Cmd(area, tagline, null, from, to), owner, default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Equal(0, uow.Saves);
    }

    [Fact]
    public async Task Too_long_tagline_and_too_many_keywords_are_rejected()
    {
        var h = new UpdateListingHandler(repo, uow);
        Assert.Equal(ErrorKind.Validation, (await h.HandleAsync(shop.Id, Cmd(tagline: new string('x', 201)), owner, default)).Error!.Kind);
        var many = Enumerable.Range(0, 31).Select(i => "keyword" + i).ToArray();
        Assert.Equal(ErrorKind.Validation, (await h.HandleAsync(shop.Id, Cmd(keywords: many), owner, default)).Error!.Kind);
    }

    [Fact]
    public async Task Get_returns_only_listing_fields_for_the_owner()
    {
        var r = await new GetListingHandler(repo).HandleAsync(shop.Id, owner, default);
        Assert.True(r.IsSuccess);
        Assert.Equal("shop1", r.Value!.Subdomain);
        Assert.Equal(["attar"], r.Value.Keywords);
    }
}
