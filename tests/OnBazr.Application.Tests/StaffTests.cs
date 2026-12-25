using OnBazr.Application.Common;
using OnBazr.Application.Users;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class StaffTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeUsers users = new();
    private readonly FakeUow uow = new();
    private readonly FakeEmail email = new();
    private readonly User adminUser = User.Create("admin@onbazr.test", "Admin", UserRole.Admin, Now);
    private readonly CurrentUser admin;

    public StaffTests()
    {
        users.Items.Add(adminUser);
        admin = new CurrentUser(adminUser.Id, UserRole.Admin);
    }

    private AddStaffHandler Add() => new(users, new FixedClock(Now), uow, email, new FakeHasher());
    private UpdateStaffHandler Update() => new(users, uow);
    private RemoveStaffHandler Remove() => new(users, uow);

    [Fact]
    public async Task Admin_adds_a_manager_who_is_emailed()
    {
        var r = await Add().HandleAsync(new(" New@OnBazr.test ", "New Person", "Manager", "password-123"), admin, default);
        Assert.True(r.IsSuccess);
        Assert.Null(r.Value!.Notice);
        Assert.Equal(2, r.Value.Members.Count);
        Assert.Equal(("new@onbazr.test", "Manager"), Assert.Single(email.StaffInvites));
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Owner)]
    public async Task Only_admins_can_list_add_or_change_staff(UserRole role)
    {
        var caller = new CurrentUser(Guid.NewGuid(), role);
        Assert.Equal(ErrorKind.Forbidden, (await new ListStaffHandler(users).HandleAsync(caller, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await Add().HandleAsync(new("x@onbazr.test", "X", "Admin", "password-123"), caller, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await Update().HandleAsync(adminUser.Id, new("A", "Admin", false), caller, default)).Error!.Kind);
        Assert.Equal(0, uow.Saves);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("2")]
    [InlineData("")]
    public async Task Only_admin_or_manager_roles_are_accepted(string role)
    {
        var r = await Add().HandleAsync(new("x@onbazr.test", "X", role, "password-123"), admin, default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Single(users.Items);
    }

    [Fact]
    public async Task A_customer_login_is_promoted_with_a_warning()
    {
        var customer = User.Create("shop@shop.test", "Shop", UserRole.Owner, Now);
        users.Items.Add(customer);
        var r = await Add().HandleAsync(new("shop@shop.test", "Ignored", "Manager", "password-123"), admin, default);
        Assert.Equal(UserRole.Manager, customer.Role);
        Assert.Contains("every shop", r.Value!.Notice);
        Assert.Equal(2, users.Items.Count);
    }

    [Fact]
    public async Task Adding_existing_staff_is_a_conflict()
    {
        var r = await Add().HandleAsync(new("admin@onbazr.test", "Again", "Manager", "password-123"), admin, default);
        Assert.Equal(ErrorKind.Conflict, r.Error!.Kind);
        Assert.Equal(UserRole.Admin, adminUser.Role);
    }

    [Fact]
    public async Task A_failed_invite_keeps_the_new_staff_member()
    {
        email.FailInvites = true;
        var r = await Add().HandleAsync(new("m@onbazr.test", "M", "Manager", "password-123"), admin, default);
        Assert.True(r.IsSuccess);
        Assert.Contains("could not send", r.Value!.Notice);
    }

    [Fact]
    public async Task Admin_changes_role_name_and_switches_off_a_colleague()
    {
        var colleague = User.Create("c@onbazr.test", "C", UserRole.Manager, Now);
        users.Items.Add(colleague);
        var r = await Update().HandleAsync(colleague.Id, new("Colleague", "Admin", false), admin, default);
        Assert.True(r.IsSuccess);
        Assert.Equal(("Colleague", UserRole.Admin, false), (colleague.DisplayName, colleague.Role, colleague.IsActive));
    }

    [Theory]
    [InlineData("Manager", true)]
    [InlineData("Admin", false)]
    public async Task Admin_cannot_demote_or_switch_off_themselves(string role, bool active)
    {
        var r = await Update().HandleAsync(adminUser.Id, new("Admin", role, active), admin, default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Equal((UserRole.Admin, true), (adminUser.Role, adminUser.IsActive));
        Assert.Equal(0, uow.Saves);
    }

    [Fact]
    public async Task Customers_cannot_be_edited_from_the_staff_screen()
    {
        var customer = User.Create("shop@shop.test", "Shop", UserRole.Owner, Now);
        users.Items.Add(customer);
        var r = await Update().HandleAsync(customer.Id, new("Shop", "Manager", true), admin, default);
        Assert.Equal(ErrorKind.NotFound, r.Error!.Kind);
    }

    [Fact]
    public async Task Admin_removes_a_manager_who_keeps_an_ordinary_login_without_staff_access()
    {
        var manager = User.Create("mgr@onbazr.test", "Mgr", UserRole.Manager, Now);
        users.Items.Add(manager);
        var r = await Remove().HandleAsync(manager.Id, admin, default);
        Assert.True(r.IsSuccess);
        Assert.Equal(UserRole.Owner, manager.Role);
        Assert.True(manager.IsActive);                    // the account itself is kept
        Assert.DoesNotContain(r.Value!.Members, m => m.Id == manager.Id);
        Assert.Single(r.Value.Members);
    }

    [Fact]
    public async Task Admin_cannot_remove_themselves()
    {
        var r = await Remove().HandleAsync(adminUser.Id, admin, default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Equal(UserRole.Admin, adminUser.Role);
    }

    [Fact]
    public async Task Only_admins_can_remove_staff_and_only_staff_can_be_removed()
    {
        var manager = User.Create("mgr2@onbazr.test", "Mgr", UserRole.Manager, Now);
        var customer = User.Create("cust@shop.test", "Cust", UserRole.Owner, Now);
        users.Items.AddRange([manager, customer]);
        var byManager = await Remove().HandleAsync(adminUser.Id, new CurrentUser(manager.Id, UserRole.Manager), default);
        Assert.Equal(ErrorKind.Forbidden, byManager.Error!.Kind);
        Assert.Equal(ErrorKind.NotFound, (await Remove().HandleAsync(customer.Id, admin, default)).Error!.Kind);
        Assert.Equal(ErrorKind.NotFound, (await Remove().HandleAsync(Guid.NewGuid(), admin, default)).Error!.Kind);
    }
}
