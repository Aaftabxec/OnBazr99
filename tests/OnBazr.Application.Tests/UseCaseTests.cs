using OnBazr.Application.Auth;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class OtpAuthTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeUsers users = new();
    private readonly FakeOtps otps = new();
    private readonly FakeEmail email = new();
    private readonly FixedClock clock = new(Now);
    private readonly FakeUow uow = new();

    private RequestOtpHandler Request() => new(users, otps, new FixedCode("123456"), new PlainHasher(), email, clock, uow);
    private VerifyOtpHandler Verify() => new(users, otps, new PlainHasher(), new FakeTokens(), clock, uow);

    [Fact]
    public async Task Unknown_email_succeeds_silently_and_sends_nothing()
    {
        var r = await Request().HandleAsync(new("nobody@x.com"), default);
        Assert.True(r.IsSuccess);
        Assert.Empty(email.Sent);
    }

    [Fact]
    public async Task Known_user_gets_code_and_can_sign_in()
    {
        users.Items.Add(User.Create("Admin@OnBazr.test", "Admin", UserRole.Admin, Now));
        await Request().HandleAsync(new("admin@onbazr.test"), default);
        Assert.Single(email.Sent);

        var r = await Verify().HandleAsync(new("admin@onbazr.test", email.Sent[0].Code), default);
        Assert.True(r.IsSuccess);
        Assert.Equal("Admin", r.Value!.Role);
    }

    [Fact]
    public async Task Wrong_code_is_rejected()
    {
        users.Items.Add(User.Create("a@b.com", "A", UserRole.Owner, Now));
        await Request().HandleAsync(new("a@b.com"), default);
        var r = await Verify().HandleAsync(new("a@b.com", "000000"), default);
        Assert.Equal(ErrorKind.Unauthorized, r.Error!.Kind);
    }

    [Fact]
    public async Task Requests_are_rate_limited()
    {
        users.Items.Add(User.Create("a@b.com", "A", UserRole.Owner, Now));
        for (var i = 0; i < RequestOtpHandler.MaxRequestsPerHour; i++)
            Assert.True((await Request().HandleAsync(new("a@b.com"), default)).IsSuccess);
        Assert.False((await Request().HandleAsync(new("a@b.com"), default)).IsSuccess);
    }
}

public class OtpSignUpTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeUsers users = new();
    private readonly FakeOtps otps = new();
    private readonly FakeEmail email = new();
    private readonly FixedClock clock = new(Now);
    private readonly FakeUow uow = new();

    private RequestSignUpCodeHandler Request() => new(users, otps, new FixedCode("123456"), new PlainHasher(), email, clock, uow);
    private VerifySignUpCodeHandler Verify() => new(users, otps, new PlainHasher(), new FakeTokens(), new SignUpLimiter(), clock, uow);

    [Fact]
    public async Task Right_code_creates_a_password_less_account_and_signs_in()
    {
        Assert.True((await Request().HandleAsync(new("Asha", "Asha@X.com"), default)).IsSuccess);
        Assert.Single(email.Sent);

        var r = await Verify().HandleAsync(new("Asha", "asha@x.com", email.Sent[0].Code), default);
        Assert.True(r.IsSuccess);
        var user = Assert.Single(users.Items);
        Assert.Equal("asha@x.com", user.Email);
        Assert.Null(user.PasswordHash);
        Assert.Equal(UserRole.Owner, user.Role);
    }

    [Fact]
    public async Task Wrong_code_creates_nothing()
    {
        await Request().HandleAsync(new("Asha", "asha@x.com"), default);
        var r = await Verify().HandleAsync(new("Asha", "asha@x.com", "000000"), default);
        Assert.Equal(ErrorKind.Unauthorized, r.Error!.Kind);
        Assert.Empty(users.Items);
    }

    [Fact]
    public async Task Existing_email_is_told_to_sign_in_and_no_code_is_sent()
    {
        users.Items.Add(User.Create("asha@x.com", "Asha", UserRole.Owner, Now));
        var r = await Request().HandleAsync(new("Asha", "asha@x.com"), default);
        Assert.Equal(ErrorKind.Conflict, r.Error!.Kind);
        Assert.Empty(email.Sent);
    }

    [Fact]
    public async Task Missing_name_is_refused()
    {
        var r = await Request().HandleAsync(new("  ", "asha@x.com"), default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
        Assert.Empty(email.Sent);
    }

    [Fact]
    public async Task A_code_that_cannot_be_emailed_gives_a_plain_error()
    {
        users.Items.Add(User.Create("a@b.com", "A", UserRole.Owner, Now));
        email.FailCodes = true;
        var r = await new RequestOtpHandler(users, otps, new FixedCode("123456"), new PlainHasher(), email, clock, uow)
            .HandleAsync(new("a@b.com"), default);
        Assert.False(r.IsSuccess);
        Assert.Contains("could not send", r.Error!.Message);
    }
}

public class RecordPaymentTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Staff_payment_makes_business_live_and_owner_cannot_record()
    {
        var repo = new FakeBusinesses();
        var b = Business.Register("Shop", "shop1", Guid.NewGuid(), "Area", "", [], SiteSource.Template, HostingMode.Hosted, null, Now);
        repo.Items.Add(b);
        var handler = new RecordPaymentHandler(repo, new FakePayments(), new AnnualFee(), new FixedClock(Now), new FakeUow());

        var denied = await handler.HandleAsync(b.Id, new(Guid.NewGuid(), UserRole.Owner), default);
        Assert.Equal(ErrorKind.Forbidden, denied.Error!.Kind);

        var ok = await handler.HandleAsync(b.Id, new(Guid.NewGuid(), UserRole.Manager), default);
        Assert.True(ok.IsSuccess);
        Assert.True(b.IsLive(Now.AddDays(10)));

        var missing = await handler.HandleAsync(Guid.NewGuid(), new(Guid.NewGuid(), UserRole.Admin), default);
        Assert.Equal(ErrorKind.NotFound, missing.Error!.Kind);
    }
}

public class RegisterBusinessTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeBusinesses businesses = new();
    private readonly FakeCategories categories = new();
    private readonly FakeUsers users = new();
    private readonly Category perfume = Category.Create("perfume", "Perfume and fragrance");

    public RegisterBusinessTests() => categories.Items.Add(perfume);

    private RegisterBusinessHandler Handler() => new(businesses, categories, users, new FixedClock(Now), new FakeUow(), new FakeHasher());

    private RegisterBusinessCommand Cmd(string sub = "lakhani") => new(
        "Lakhani Perfumes", sub, perfume.Id, "Khade Bazaar", "Attars", ["attar", "oud"], ["UPI", "Cash"],
        100, 5000, SiteSource.Template, HostingMode.Hosted, null, null, "owner@lakhani.test", "Lakhani", "password-123");

    [Fact]
    public async Task Owner_role_cannot_register()
    {
        var r = await Handler().HandleAsync(Cmd(), new(Guid.NewGuid(), UserRole.Owner), default);
        Assert.Equal(ErrorKind.Forbidden, r.Error!.Kind);
    }

    [Fact]
    public async Task Manager_registers_business_and_creates_owner_account()
    {
        var r = await Handler().HandleAsync(Cmd(), new(Guid.NewGuid(), UserRole.Manager), default);
        Assert.True(r.IsSuccess);
        Assert.Single(businesses.Items);
        Assert.Equal(UserRole.Owner, users.Items.Single().Role);
        Assert.Equal(users.Items.Single().Id, businesses.Items[0].OwnerUserId);
    }

    [Fact]
    public async Task Duplicate_subdomain_conflicts()
    {
        var caller = new CurrentUser(Guid.NewGuid(), UserRole.Admin);
        await Handler().HandleAsync(Cmd(), caller, default);
        var r = await Handler().HandleAsync(Cmd(), caller, default);
        Assert.Equal(ErrorKind.Conflict, r.Error!.Kind);
    }

    [Fact]
    public async Task Reserved_subdomain_is_a_validation_error()
    {
        var r = await Handler().HandleAsync(Cmd("admin"), new(Guid.NewGuid(), UserRole.Admin), default);
        Assert.Equal(ErrorKind.Validation, r.Error!.Kind);
    }
}

