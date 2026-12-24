using OnBazr.Application.Auth;
using OnBazr.Application.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

internal sealed class AddStaffHandlerFor(FakeUsers users, FakeHasher hasher, FakeUow uow)
{
    public OnBazr.Application.Users.AddStaffHandler Handler { get; } =
        new(users, new FixedClock(new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero)), uow, new FakeEmail(), hasher);
}

public class PasswordTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeUsers users = new();
    private readonly FakeHasher hasher = new();
    private readonly LoginThrottle throttle = new();
    private readonly FakeUow uow = new();
    private readonly User admin;

    public PasswordTests()
    {
        admin = User.Create("Admin@OnBazr.test", "Admin", UserRole.Admin, Now);
        admin.SetPasswordHash(hasher.Hash("correct-horse"));
        users.Items.Add(admin);
    }

    private LoginHandler Login() => new(users, hasher, new FakeTokens(), throttle, new FixedClock(Now));

    [Fact]
    public async Task Right_email_and_password_signs_in_whatever_the_email_case()
    {
        var r = await Login().HandleAsync(new(" ADMIN@onbazr.test ", "correct-horse"), default);
        Assert.True(r.IsSuccess);
        Assert.Equal(("admin@onbazr.test", "Admin"), (r.Value!.Email, r.Value.Role));
    }

    [Fact]
    public async Task Wrong_password_unknown_email_and_no_password_all_give_the_same_answer()
    {
        var noPassword = User.Create("new@onbazr.test", "New", UserRole.Owner, Now);
        users.Items.Add(noPassword);
        var wrong = await Login().HandleAsync(new("admin@onbazr.test", "nope"), default);
        var unknown = await Login().HandleAsync(new("nobody@onbazr.test", "correct-horse"), default);
        var none = await Login().HandleAsync(new("new@onbazr.test", ""), default);
        foreach (var r in new[] { wrong, unknown, none })
        {
            Assert.Equal(ErrorKind.Unauthorized, r.Error!.Kind);
            Assert.Equal("The email or password is wrong.", r.Error.Message);
        }
    }

    [Fact]
    public async Task A_switched_off_account_cannot_sign_in_even_with_the_right_password()
    {
        admin.Deactivate();
        var r = await Login().HandleAsync(new("admin@onbazr.test", "correct-horse"), default);
        Assert.Equal(ErrorKind.Unauthorized, r.Error!.Kind);
    }

    [Fact]
    public async Task Repeated_wrong_passwords_lock_sign_in_until_the_window_passes()
    {
        for (var i = 0; i < LoginThrottle.MaxFailures; i++)
            await Login().HandleAsync(new("admin@onbazr.test", "wrong"), default);

        var locked = await Login().HandleAsync(new("admin@onbazr.test", "correct-horse"), default);
        Assert.Equal(ErrorKind.Validation, locked.Error!.Kind);

        var later = new LoginHandler(users, hasher, new FakeTokens(), throttle, new FixedClock(Now.Add(LoginThrottle.Window).AddSeconds(1)));
        Assert.True((await later.HandleAsync(new("admin@onbazr.test", "correct-horse"), default)).IsSuccess);
    }

    [Fact]
    public async Task A_good_sign_in_clears_earlier_failures()
    {
        for (var i = 0; i < LoginThrottle.MaxFailures - 1; i++)
            await Login().HandleAsync(new("admin@onbazr.test", "wrong"), default);
        Assert.True((await Login().HandleAsync(new("admin@onbazr.test", "correct-horse"), default)).IsSuccess);
        await Login().HandleAsync(new("admin@onbazr.test", "wrong"), default);
        Assert.True((await Login().HandleAsync(new("admin@onbazr.test", "correct-horse"), default)).IsSuccess);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    public void Weak_passwords_are_refused(string? password) => Assert.NotNull(PasswordRules.Check(password));

    [Fact]
    public void Long_enough_passwords_are_accepted() => Assert.Null(PasswordRules.Check("long-enough-1"));

    [Fact]
    public async Task Only_an_admin_can_set_a_password_and_the_new_one_works()
    {
        var owner = User.Create("shop@shop.test", "Shop", UserRole.Owner, Now);
        users.Items.Add(owner);
        var handler = new SetPasswordHandler(users, hasher, uow);

        var denied = await handler.HandleAsync(new("shop@shop.test", "new-password-1"), new(Guid.NewGuid(), UserRole.Manager), default);
        Assert.Equal(ErrorKind.Forbidden, denied.Error!.Kind);
        Assert.Null(owner.PasswordHash);

        var weak = await handler.HandleAsync(new("shop@shop.test", "short"), new(admin.Id, UserRole.Admin), default);
        Assert.Equal(ErrorKind.Validation, weak.Error!.Kind);

        var missing = await handler.HandleAsync(new("nobody@shop.test", "new-password-1"), new(admin.Id, UserRole.Admin), default);
        Assert.Equal(ErrorKind.NotFound, missing.Error!.Kind);

        Assert.True((await handler.HandleAsync(new("shop@shop.test", "new-password-1"), new(admin.Id, UserRole.Admin), default)).IsSuccess);
        Assert.True((await Login().HandleAsync(new("shop@shop.test", "new-password-1"), default)).IsSuccess);
    }

    private SignUpHandler SignUp(SignUpLimiter? limiter = null) =>
        new(users, hasher, new FakeTokens(), limiter ?? new SignUpLimiter(), new FixedClock(Now), uow);

    [Fact]
    public async Task Sign_up_creates_a_flagged_owner_account_and_signs_the_person_in()
    {
        var r = await SignUp().HandleAsync(new("Sam", " Sam@Shop.test ", "long-enough-1"), default);
        Assert.True(r.IsSuccess);
        Assert.Equal(("sam@shop.test", "Owner"), (r.Value!.Email, r.Value.Role));
        var sam = users.Items.Single(u => u.Email == "sam@shop.test");
        Assert.True(sam.SelfRegistered);
        Assert.True((await Login().HandleAsync(new("sam@shop.test", "long-enough-1"), default)).IsSuccess);
    }

    [Fact]
    public async Task Sign_up_refuses_taken_emails_weak_passwords_and_bad_input()
    {
        Assert.Equal(ErrorKind.Conflict, (await SignUp().HandleAsync(new("X", "admin@onbazr.test", "long-enough-1"), default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await SignUp().HandleAsync(new("X", "x@shop.test", "short"), default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await SignUp().HandleAsync(new("X", "not-an-email", "long-enough-1"), default)).Error!.Kind);
        Assert.Equal(ErrorKind.Validation, (await SignUp().HandleAsync(new(" ", "y@shop.test", "long-enough-1"), default)).Error!.Kind);
        Assert.Single(users.Items);
    }

    [Fact]
    public async Task Sign_ups_are_limited_per_hour()
    {
        var limiter = new SignUpLimiter();
        for (var i = 0; i < SignUpLimiter.MaxPerHour; i++)
            Assert.True((await SignUp(limiter).HandleAsync(new("N", $"n{i}@shop.test", "long-enough-1"), default)).IsSuccess);
        Assert.Equal(ErrorKind.Validation, (await SignUp(limiter).HandleAsync(new("N", "extra@shop.test", "long-enough-1"), default)).Error!.Kind);
    }

    [Fact]
    public async Task A_stranger_who_signed_up_with_someone_elses_email_loses_it_when_staff_attach_it()
    {
        // The attacker registers the victim's email first and knows its password.
        await SignUp().HandleAsync(new("Mallory", "victim@shop.test", "attackers-password"), default);
        var account = users.Items.Single(u => u.Email == "victim@shop.test");

        // Staff add the real victim as a manager. They must give a new password, which replaces the attacker's.
        var staff = new AddStaffHandlerFor(users, hasher, uow).Handler;
        var noPassword = await staff.HandleAsync(new("victim@shop.test", "Victim", "Manager"), new(admin.Id, UserRole.Admin), default);
        Assert.Equal(ErrorKind.Validation, noPassword.Error!.Kind);
        Assert.Equal(UserRole.Owner, account.Role);

        var ok = await staff.HandleAsync(new("victim@shop.test", "Victim", "Manager", "victims-new-password"), new(admin.Id, UserRole.Admin), default);
        Assert.True(ok.IsSuccess);
        Assert.False(account.SelfRegistered);
        Assert.False((await Login().HandleAsync(new("victim@shop.test", "attackers-password"), default)).IsSuccess);
        Assert.True((await Login().HandleAsync(new("victim@shop.test", "victims-new-password"), default)).IsSuccess);
    }

    [Fact]
    public void Apply_to_a_self_registered_account_needs_and_uses_a_new_password()
    {
        var u = User.RegisterSelf("s@shop.test", "S", Now);
        u.SetPasswordHash(hasher.Hash("attackers-password"));
        var before = u.PasswordHash;

        Assert.NotNull(PasswordRules.Apply(u, null, hasher, mayReplace: false));
        Assert.True(u.SelfRegistered);
        Assert.Null(PasswordRules.Apply(u, "owner-chosen-1", hasher, mayReplace: false));
        Assert.NotEqual(before, u.PasswordHash);
        Assert.False(u.SelfRegistered);
    }

    [Fact]
    public void Changing_the_password_changes_the_session_stamp()
    {
        var a = PasswordStamp.Of(hasher.Hash("one-password"));
        Assert.Equal(a, PasswordStamp.Of(hasher.Hash("one-password")));
        Assert.NotEqual(a, PasswordStamp.Of(hasher.Hash("two-password")));
        Assert.Equal(16, a.Length);
    }

    [Fact]
    public void Apply_requires_a_password_for_new_accounts_and_never_replaces_unless_allowed()
    {
        var fresh = User.Create("a@b.test", "A", UserRole.Owner, Now);
        Assert.NotNull(PasswordRules.Apply(fresh, null, hasher, mayReplace: false));
        Assert.NotNull(PasswordRules.Apply(fresh, "short", hasher, mayReplace: false));
        Assert.Null(PasswordRules.Apply(fresh, "first-password", hasher, mayReplace: false));

        var before = fresh.PasswordHash;
        Assert.Null(PasswordRules.Apply(fresh, "someone-elses-try", hasher, mayReplace: false));
        Assert.Equal(before, fresh.PasswordHash);
        Assert.Null(PasswordRules.Apply(fresh, null, hasher, mayReplace: true));
        Assert.Equal(before, fresh.PasswordHash);
        Assert.Null(PasswordRules.Apply(fresh, "replacement-1", hasher, mayReplace: true));
        Assert.NotEqual(before, fresh.PasswordHash);
    }
}
