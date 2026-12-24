using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class TeamTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeBusinesses repo = new();
    private readonly FakeUsers users = new();
    private readonly FakeUow uow = new();
    private readonly FixedClock clock = new(Now);
    private readonly FakeEmail email = new();
    private readonly Business shop;
    private readonly User ownerUser;
    private readonly CurrentUser owner;
    private readonly CurrentUser staff = new(Guid.NewGuid(), UserRole.Manager);

    public TeamTests()
    {
        ownerUser = User.Create("owner@shop.test", "Owner", UserRole.Owner, Now);
        users.Items.Add(ownerUser);
        owner = new CurrentUser(ownerUser.Id, UserRole.Owner);
        shop = Business.Register("Shop", "shop1", Guid.NewGuid(), "Camp", "", [], SiteSource.Template, HostingMode.Hosted, null, Now);
        shop.AssignOwner(ownerUser.Id);
        repo.Items.Add(shop);
    }

    private AddTeamMemberHandler Add() => new(repo, users, clock, uow, email, new FakeHasher());
    private RemoveTeamMemberHandler Remove() => new(repo, users, uow);

    [Fact]
    public async Task Owner_adds_a_new_login_which_can_then_manage_the_shop()
    {
        var r = await Add().HandleAsync(shop.Id, new("Helper@Shop.test", "Helper", "password-123"), owner, default);
        Assert.True(r.IsSuccess);
        var helper = users.Items.Single(u => u.Email == "helper@shop.test");
        Assert.Equal(UserRole.Owner, helper.Role);
        Assert.True(shop.CanBeManagedBy(helper.Id, false));
        Assert.Equal(2, r.Value!.Members.Count);
        Assert.True(r.Value.Members[0].IsOwner);
        Assert.True(r.Value.CanManage);
        Assert.Equal(1, uow.Saves);
    }

    [Fact]
    public async Task Adding_a_login_sends_an_invite_email_naming_the_shop()
    {
        var r = await Add().HandleAsync(shop.Id, new(" Helper@Shop.test ", " Helper ", "password-123"), owner, default);
        Assert.Null(r.Value!.Notice);
        var invite = Assert.Single(email.Invites);
        Assert.Equal(("Helper@Shop.test", "Helper", "Shop"), invite);
    }

    [Fact]
    public async Task A_failed_invite_email_keeps_the_login_and_tells_the_caller()
    {
        email.FailInvites = true;
        var r = await Add().HandleAsync(shop.Id, new("helper@shop.test", "Helper", "password-123"), owner, default);
        Assert.True(r.IsSuccess);
        Assert.Contains("could not send", r.Value!.Notice);
        Assert.Equal(2, r.Value.Members.Count);
    }

    [Fact]
    public async Task Rejected_additions_send_no_email()
    {
        await Add().HandleAsync(shop.Id, new("owner@shop.test", "Owner", "password-123"), owner, default);
        await Add().HandleAsync(shop.Id, new("x@shop.test", "X", "password-123"), new CurrentUser(Guid.NewGuid(), UserRole.Owner), default);
        Assert.Empty(email.Invites);
    }

    [Fact]
    public async Task Existing_customer_account_is_reused_not_duplicated()
    {
        var other = User.Create("multi@shop.test", "Multi", UserRole.Owner, Now);
        other.SetPasswordHash("existing");
        users.Items.Add(other);
        var before = users.Items.Count;
        var r = await Add().HandleAsync(shop.Id, new("multi@shop.test", "ignored", "password-123"), owner, default);
        Assert.True(r.IsSuccess);
        Assert.Equal(before, users.Items.Count);
        Assert.True(shop.CanBeManagedBy(other.Id, false));
    }

    [Fact]
    public async Task A_team_member_can_edit_but_cannot_add_or_remove_logins()
    {
        await Add().HandleAsync(shop.Id, new("helper@shop.test", "Helper", "password-123"), owner, default);
        var helper = users.Items.Single(u => u.Email == "helper@shop.test");
        var helperCaller = new CurrentUser(helper.Id, UserRole.Owner);

        var view = await new GetTeamHandler(repo, users).HandleAsync(shop.Id, helperCaller, default);
        Assert.True(view.IsSuccess);
        Assert.False(view.Value!.CanManage);

        var add = await Add().HandleAsync(shop.Id, new("third@shop.test", "Third", "password-123"), helperCaller, default);
        Assert.Equal(ErrorKind.Forbidden, add.Error!.Kind);
        var remove = await Remove().HandleAsync(shop.Id, ownerUser.Id, helperCaller, default);
        Assert.Equal(ErrorKind.Forbidden, remove.Error!.Kind);
    }

    [Fact]
    public async Task Stranger_cannot_see_or_change_the_team()
    {
        var stranger = new CurrentUser(Guid.NewGuid(), UserRole.Owner);
        Assert.Equal(ErrorKind.Forbidden, (await new GetTeamHandler(repo, users).HandleAsync(shop.Id, stranger, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await Add().HandleAsync(shop.Id, new("x@shop.test", "X", "password-123"), stranger, default)).Error!.Kind);
        Assert.Equal(0, uow.Saves);
    }

    [Fact]
    public async Task Staff_can_manage_any_shop_team()
    {
        var r = await Add().HandleAsync(shop.Id, new("helper@shop.test", "Helper", "password-123"), staff, default);
        Assert.True(r.IsSuccess);
        Assert.True(r.Value!.CanManage);
    }

    [Fact]
    public async Task Staff_emails_the_owner_and_duplicates_are_rejected()
    {
        users.Items.Add(User.Create("boss@onbazr.test", "Boss", UserRole.Admin, Now));
        Assert.Equal(ErrorKind.Validation, (await Add().HandleAsync(shop.Id, new("boss@onbazr.test", "Boss", "password-123"), owner, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await Add().HandleAsync(shop.Id, new("owner@shop.test", "Owner", "password-123"), owner, default)).Error!.Kind);
        await Add().HandleAsync(shop.Id, new("helper@shop.test", "Helper", "password-123"), owner, default);
        Assert.Equal(ErrorKind.Validation, (await Add().HandleAsync(shop.Id, new("HELPER@shop.test", "Helper", "password-123"), owner, default)).Error!.Kind);
    }

    [Fact]
    public async Task Bad_email_or_missing_name_is_rejected()
    {
        Assert.Equal(ErrorKind.Validation, (await Add().HandleAsync(shop.Id, new("not-an-email", "Name", "password-123"), owner, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await Add().HandleAsync(shop.Id, new("ok@shop.test", " ", "password-123"), owner, default)).Error!.Kind);
    }

    [Fact]
    public async Task Team_size_is_limited()
    {
        for (var i = 0; i < Business.MaxLogins - 1; i++)
            Assert.True((await Add().HandleAsync(shop.Id, new($"m{i}@shop.test", "M", "password-123"), owner, default)).IsSuccess);
        var r = await Add().HandleAsync(shop.Id, new("one-too-many@shop.test", "M", "password-123"), owner, default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
    }

    [Fact]
    public async Task Removing_a_login_ends_its_access_and_the_owner_cannot_be_removed()
    {
        await Add().HandleAsync(shop.Id, new("helper@shop.test", "Helper", "password-123"), owner, default);
        var helper = users.Items.Single(u => u.Email == "helper@shop.test");

        Assert.Equal(ErrorKind.Validation, (await Remove().HandleAsync(shop.Id, ownerUser.Id, owner, default)).Error!.Kind);
        var r = await Remove().HandleAsync(shop.Id, helper.Id, owner, default);
        Assert.True(r.IsSuccess);
        Assert.False(shop.CanBeManagedBy(helper.Id, false));
        Assert.Equal(ErrorKind.NotFound, (await Remove().HandleAsync(shop.Id, helper.Id, owner, default)).Error!.Kind);
    }
}

