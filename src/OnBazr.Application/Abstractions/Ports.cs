using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Abstractions;

public interface IClock { DateTimeOffset UtcNow { get; } }

public interface IUnitOfWork { Task SaveChangesAsync(CancellationToken ct); }

public interface IEmailSender
{
    /// <summary>False for the development sender that only writes to the log, so the screen can say nothing was delivered.</summary>
    bool DeliversMail => true;
    Task SendOtpAsync(string email, string code, CancellationToken ct);
    Task SendStaffInviteAsync(string email, string name, string role, CancellationToken ct);
    Task SendTeamInviteAsync(string email, string name, string shopName, CancellationToken ct);
    Task SendNewOrderAsync(string email, string shopName, Guid businessId, OrderAlert order, CancellationToken ct);
    /// <param name="daysLeft">Whole days until the year ends. Zero or less means it has ended.</param>
    Task SendRenewalReminderAsync(string email, string shopName, Guid businessId, int daysLeft, DateTimeOffset paidUntil, CancellationToken ct);
    /// <summary>Tells an owner their approved shop is waiting for the yearly payment before it goes live.</summary>
    Task SendPaymentWaitingAsync(string email, string shopName, Guid businessId, CancellationToken ct);
    /// <summary>A message OnBazr staff wrote to a shop's owner.</summary>
    Task SendNoticeAsync(string email, string subject, string message, CancellationToken ct);
}

public interface ICallLogRepository
{
    Task AddAsync(CallLog call, CancellationToken ct);
    Task<IReadOnlyList<CallLog>> ListForBusinessAsync(Guid businessId, CancellationToken ct);
}

/// <summary>What a shop is told when an order arrives.</summary>
public sealed record OrderAlert(
    string Reference, string CustomerName, string Phone, string? Address, string? Note,
    IReadOnlyList<string> Lines, long? TotalPaise);

/// <summary>Tells a shop's people about a new order without making the customer wait. Never throws.</summary>
public interface IOrderAlerts
{
    void Send(IReadOnlyList<string> emails, string shopName, Guid businessId, OrderAlert order);
}

public interface IOtpCodeGenerator { string NewCode(); }

public interface IOtpHasher { string Hash(string email, string code); }

public interface ITokenService { string Issue(User user); }

public interface IPasswordHasher
{
    string Hash(string password);
    /// <summary>False for a wrong password and for no stored hash. Takes the same time either way.</summary>
    bool Verify(string password, string? hash);
}

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct);
    Task<IReadOnlyList<User>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task AddAsync(User user, CancellationToken ct);
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<User>> ListStaffAsync(CancellationToken ct);
}

public interface IOtpRepository
{
    Task AddAsync(EmailOtp otp, CancellationToken ct);
    Task<EmailOtp?> GetLatestAsync(string email, CancellationToken ct);
    Task<int> CountIssuedSinceAsync(string email, DateTimeOffset since, CancellationToken ct);
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<Category>> ListAsync(CancellationToken ct);
    Task<Category?> GetByIdAsync(Guid id, CancellationToken ct);
}

public interface IBusinessRequestRepository
{
    Task AddAsync(BusinessRequest request, CancellationToken ct);
    Task<BusinessRequest?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<BusinessRequest>> ListForUserAsync(Guid userId, CancellationToken ct);
    /// <summary>Newest first, open requests before reviewed ones.</summary>
    Task<IReadOnlyList<BusinessRequest>> ListAllAsync(CancellationToken ct);
    Task<int> CountOpenForUserAsync(Guid userId, CancellationToken ct);
    Task<bool> OpenSubdomainExistsAsync(string subdomain, CancellationToken ct);
}

/// <summary>What the payment provider says about an order we created.</summary>
public sealed record GatewayOrder(string Id, long AmountPaise);
public sealed record GatewayOrderStatus(string Id, long AmountPaise, long AmountPaidPaise, bool Paid, string? PaymentId);

public interface IPaymentGateway
{
    /// <summary>False until the provider's keys are set. Nothing can be paid online while this is false.</summary>
    bool IsEnabled { get; }
    string ProviderName { get; }
    /// <summary>The public key the browser needs to open the provider's checkout.</summary>
    string PublicKey { get; }
    Task<GatewayOrder> CreateOrderAsync(long amountPaise, string currency, string receipt, CancellationToken ct);
    /// <summary>Asks the provider directly, so the answer cannot be forged from the browser.</summary>
    Task<GatewayOrderStatus> GetOrderAsync(string orderId, CancellationToken ct);
}

public interface IPaymentRepository
{
    Task AddAsync(Payment payment, CancellationToken ct);
    Task<Payment?> GetByOrderIdAsync(string providerOrderId, CancellationToken ct);
    Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct);
    /// <summary>Paid payments only, newest first.</summary>
    Task<IReadOnlyList<Payment>> ListPaidForBusinessAsync(Guid businessId, CancellationToken ct);
}

public interface IOrderRepository
{
    Task AddAsync(Order order, CancellationToken ct);
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct);
    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<Order>> ListForBusinessAsync(Guid businessId, CancellationToken ct);
}

public sealed record LiveSite(string Subdomain, DateTimeOffset? UpdatedAt);

public interface IBusinessRepository
{
    Task AddAsync(Business business, CancellationToken ct);
    Task<bool> SubdomainExistsAsync(string subdomain, CancellationToken ct);
    Task<Business?> GetBySubdomainAsync(string subdomain, CancellationToken ct);
    Task<Business?> GetByIdAsync(Guid id, CancellationToken ct);
    /// <summary>Returns the subdomain of a live, hosted business matching the subdomain or custom domain, else null.</summary>
    Task<string?> ResolveLiveSubdomainAsync(string? subdomain, string? customDomain, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<ManagedBusiness>> ListForUserAsync(Guid userId, bool isStaff, CancellationToken ct);
    /// <summary>Hosted businesses that are live now, for sitemaps.</summary>
    Task<IReadOnlyList<LiveSite>> ListLiveHostedAsync(DateTimeOffset now, CancellationToken ct);
    Task<PagedResult<BusinessSummary>> SearchAsync(BusinessSearchCriteria criteria, DateTimeOffset now, CancellationToken ct);
    /// <summary>Businesses that have been paid for at some point and are still marked active, for renewal reminders.</summary>
    Task<IReadOnlyList<Business>> ListActivePaidAsync(CancellationToken ct);
    /// <summary>Deletes a business together with its orders, payment records and team logins.</summary>
    Task RemoveAsync(Business business, CancellationToken ct);
}
