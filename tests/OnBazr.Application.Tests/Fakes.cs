using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Tests;

public sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow { get; set; } = now; }
public sealed class FakeUow : IUnitOfWork { public int Saves; public Task SaveChangesAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; } }
public sealed class FakeEmail : IEmailSender
{
    public List<(string Email, string Code)> Sent = [];
    public List<(string Email, string Name, string Shop)> Invites = [];
    public bool FailInvites;
    public bool FailCodes;
    public Task SendOtpAsync(string email, string code, CancellationToken ct)
    {
        if (FailCodes) throw new InvalidOperationException("smtp down");
        Sent.Add((email, code));
        return Task.CompletedTask;
    }
    public List<(string Email, string Role)> StaffInvites = [];
    public Task SendStaffInviteAsync(string email, string name, string role, CancellationToken ct)
    {
        if (FailInvites) throw new InvalidOperationException("smtp down");
        StaffInvites.Add((email, role));
        return Task.CompletedTask;
    }
    public Task SendTeamInviteAsync(string email, string name, string shopName, CancellationToken ct)
    {
        if (FailInvites) throw new InvalidOperationException("smtp down");
        Invites.Add((email, name, shopName));
        return Task.CompletedTask;
    }
    public List<(string Email, string Subject, string Message)> Notices = [];
    public Task SendNoticeAsync(string email, string subject, string message, CancellationToken ct)
    {
        Notices.Add((email, subject, message));
        return Task.CompletedTask;
    }
    public Task SendNewOrderAsync(string email, string shopName, Guid businessId, OrderAlert order, CancellationToken ct) => Task.CompletedTask;
    public List<(string Email, string Shop, int DaysLeft)> Reminders = [];
    public bool FailReminders;
    public Task SendRenewalReminderAsync(string email, string shopName, Guid businessId, int daysLeft, DateTimeOffset paidUntil, CancellationToken ct)
    {
        if (FailReminders) throw new InvalidOperationException("smtp down");
        Reminders.Add((email, shopName, daysLeft));
        return Task.CompletedTask;
    }
    public List<(string Email, string Shop)> PaymentNudges = [];
    public bool FailNudges;
    public Task SendPaymentWaitingAsync(string email, string shopName, Guid businessId, CancellationToken ct)
    {
        if (FailNudges) throw new InvalidOperationException("smtp down");
        PaymentNudges.Add((email, shopName));
        return Task.CompletedTask;
    }
}
public sealed class FixedCode(string code) : IOtpCodeGenerator { public string NewCode() => code; }
public sealed class PlainHasher : IOtpHasher { public string Hash(string email, string code) => email + ":" + code; }
public sealed class FakeHasher : IPasswordHasher
{
    public string Hash(string password) => "fake:" + password;
    public bool Verify(string password, string? hash) => hash is not null && hash == "fake:" + password;
}
public sealed class FakeTokens : ITokenService { public string Issue(User user) => "token-for-" + user.Email; }

public sealed class FakeUsers : IUserRepository
{
    public List<User> Items = [];
    public Task<User?> GetByEmailAsync(string email, CancellationToken ct) =>
        Task.FromResult(Items.FirstOrDefault(u => u.Email == User.NormalizeEmail(email)));
    public Task AddAsync(User user, CancellationToken ct) { Items.Add(user); return Task.CompletedTask; }
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(u => u.Id == id));
    public Task<IReadOnlyList<User>> ListStaffAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<User>>(Items.Where(u => u.IsStaff).ToList());
    public Task<IReadOnlyList<User>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<User>>(Items.Where(u => ids.Contains(u.Id)).ToList());
}

public sealed class FakeOtps : IOtpRepository
{
    public List<EmailOtp> Items = [];
    public Task AddAsync(EmailOtp otp, CancellationToken ct) { Items.Add(otp); return Task.CompletedTask; }
    public Task<EmailOtp?> GetLatestAsync(string email, CancellationToken ct) =>
        Task.FromResult(Items.LastOrDefault(o => o.Email == email));
    public Task<int> CountIssuedSinceAsync(string email, DateTimeOffset since, CancellationToken ct) =>
        Task.FromResult(Items.Count(o => o.Email == email && o.ExpiresAt - EmailOtp.Lifetime >= since));
}

public sealed class FakeCategories : ICategoryRepository
{
    public List<Category> Items = [];
    public Task<IReadOnlyList<Category>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Category>>(Items);
    public Task<Category?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));
}

public sealed class FakeBusinesses : IBusinessRepository
{
    public List<Business> Items = [];
    public Task AddAsync(Business b, CancellationToken ct) { Items.Add(b); return Task.CompletedTask; }
    public Task<bool> SubdomainExistsAsync(string s, CancellationToken ct) => Task.FromResult(Items.Any(b => b.Subdomain == s));
    public Task<Business?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(b => b.Id == id));
    public Task<string?> ResolveLiveSubdomainAsync(string? subdomain, string? customDomain, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(Items.Where(b => b.HostingMode == HostingMode.Hosted && b.IsLive(now) && (b.Subdomain == subdomain || (customDomain != null && b.CustomDomain == customDomain))).Select(b => b.Subdomain).FirstOrDefault());
    public Task<Business?> GetBySubdomainAsync(string s, CancellationToken ct) => Task.FromResult(Items.FirstOrDefault(b => b.Subdomain == s));
    public Task<IReadOnlyList<ManagedBusiness>> ListForUserAsync(Guid userId, bool isStaff, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ManagedBusiness>>([]);
    public Task<IReadOnlyList<LiveSite>> ListLiveHostedAsync(DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<LiveSite>>(Items.Where(b => b.HostingMode == HostingMode.Hosted && b.IsLive(now)).Select(b => new LiveSite(b.Subdomain, b.SiteUpdatedAt)).ToList());
    public Task<PagedResult<BusinessSummary>> SearchAsync(BusinessSearchCriteria c, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(new PagedResult<BusinessSummary>([], 0, c.Page, c.PageSize));
    public Task RemoveAsync(Business business, CancellationToken ct) { Items.Remove(business); return Task.CompletedTask; }
    public Task<IReadOnlyList<Business>> ListActivePaidAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Business>>(Items.Where(b => b.Status == BusinessStatus.Active && b.PaidUntil != null).ToList());
}

