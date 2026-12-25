using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public class ContactTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
    private readonly FakeBusinesses businesses = new();
    private readonly FakeUsers users = new();
    private readonly FakeEmail email = new();
    private readonly FakeCalls calls = new();
    private readonly User staff = User.Create("manager@onbazr.test", "Sana", UserRole.Manager, Now);
    private readonly Business shop = Business.Register("Noor", "noor", Guid.NewGuid(), "Camp", "", [], SiteSource.Template, HostingMode.Hosted, null, Now);

    private sealed class FakeCalls : ICallLogRepository
    {
        public List<CallLog> Items = [];
        public Task AddAsync(CallLog call, CancellationToken ct) { Items.Add(call); return Task.CompletedTask; }
        public Task<IReadOnlyList<CallLog>> ListForBusinessAsync(Guid businessId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CallLog>>(Items.Where(c => c.BusinessId == businessId).ToList());
    }

    private async Task<AddCallHandler> Handler()
    {
        await users.AddAsync(staff, default);
        await businesses.AddAsync(shop, default);
        return new AddCallHandler(businesses, users, calls, new FixedClock(Now), new FakeUow());
    }

    private CurrentUser Staff => new(staff.Id, UserRole.Manager);

    [Fact]
    public async Task A_call_is_saved_with_who_when_and_remark()
    {
        var result = await (await Handler()).HandleAsync(shop.Id, "98765 43210", " Will pay Monday ", Staff, default);

        Assert.True(result.IsSuccess);
        var saved = Assert.Single(calls.Items);
        Assert.Equal(("Sana", Now, "Will pay Monday"), (saved.CalledBy, saved.CalledOn, saved.Remark));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("call me", "note")]
    public async Task A_missing_remark_or_bad_number_is_refused(string phone, string remark)
    {
        var result = await (await Handler()).HandleAsync(shop.Id, phone, remark, Staff, default);

        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
        Assert.Empty(calls.Items);
    }

    [Fact]
    public async Task Owners_cannot_record_or_read_calls_or_send_notices()
    {
        var owner = new CurrentUser(Guid.NewGuid(), UserRole.Owner);

        Assert.Equal(ErrorKind.Forbidden, (await (await Handler()).HandleAsync(shop.Id, "", "x", owner, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await new ListCallsHandler(calls).HandleAsync(shop.Id, owner, default)).Error!.Kind);
        Assert.Equal(ErrorKind.Forbidden, (await new SendNotificationHandler(businesses, users, email).HandleAsync(shop.Id, "a", "b", owner, default)).Error!.Kind);
    }

    [Fact]
    public async Task A_shop_without_an_owner_login_gets_no_email()
    {
        await Handler();

        var result = await new SendNotificationHandler(businesses, users, email).HandleAsync(shop.Id, "Hello", "Message", Staff, default);

        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
        Assert.Empty(email.Notices);
    }
}
