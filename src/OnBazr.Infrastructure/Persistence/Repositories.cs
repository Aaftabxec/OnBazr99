using Microsoft.EntityFrameworkCore;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Businesses;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Infrastructure.Persistence;

public sealed class UserRepository(OnBazrDbContext db) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == User.NormalizeEmail(email), ct);
    public async Task AddAsync(User user, CancellationToken ct) => await db.Users.AddAsync(user, ct);
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct) => db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
    public async Task<IReadOnlyList<User>> ListStaffAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Role == UserRole.Admin || u.Role == UserRole.Manager)
            .OrderBy(u => u.DisplayName).ThenBy(u => u.Email).ToListAsync(ct);
    public async Task<IReadOnlyList<User>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToListAsync(ct);
}

public sealed class BusinessRequestRepository(OnBazrDbContext db) : IBusinessRequestRepository
{
    public async Task AddAsync(BusinessRequest request, CancellationToken ct) => await db.BusinessRequests.AddAsync(request, ct);

    public Task<BusinessRequest?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.BusinessRequests.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<BusinessRequest>> ListForUserAsync(Guid userId, CancellationToken ct) =>
        (await db.BusinessRequests.AsNoTracking().Where(r => r.RequesterUserId == userId).ToListAsync(ct))
            .OrderByDescending(r => r.CreatedAt).ToList();

    // Sorted in memory: SQLite cannot order DateTimeOffset, and the list is small.
    public async Task<IReadOnlyList<BusinessRequest>> ListAllAsync(CancellationToken ct) =>
        (await db.BusinessRequests.AsNoTracking().ToListAsync(ct))
            .OrderBy(r => r.IsOpen ? 0 : 1).ThenByDescending(r => r.CreatedAt).Take(500).ToList();

    public Task<int> CountOpenForUserAsync(Guid userId, CancellationToken ct) =>
        db.BusinessRequests.CountAsync(r => r.RequesterUserId == userId && r.Status == RequestStatus.Submitted, ct);

    public Task<bool> OpenSubdomainExistsAsync(string subdomain, CancellationToken ct) =>
        db.BusinessRequests.AnyAsync(r => r.Subdomain == subdomain && r.Status == RequestStatus.Submitted, ct);
}

public sealed class OrderRepository(OnBazrDbContext db) : IOrderRepository
{
    public async Task AddAsync(Order order, CancellationToken ct) => await db.Orders.AddAsync(order, ct);

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct) => db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<IReadOnlyList<Order>> ListForBusinessAsync(Guid businessId, CancellationToken ct) =>
        // Sorted here because SQLite cannot order by DateTimeOffset.
        (await db.Orders.Where(o => o.BusinessId == businessId).ToListAsync(ct)).OrderByDescending(o => o.CreatedAt).ToList();
}

public sealed class PaymentRepository(OnBazrDbContext db) : IPaymentRepository
{
    public async Task AddAsync(Payment payment, CancellationToken ct) => await db.Payments.AddAsync(payment, ct);

    public Task<Payment?> GetByOrderIdAsync(string providerOrderId, CancellationToken ct) =>
        db.Payments.FirstOrDefaultAsync(p => p.ProviderOrderId == providerOrderId, ct);

    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct) => db.Payments.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<Payment>> ListPaidForBusinessAsync(Guid businessId, CancellationToken ct) =>
        // Sorted here because SQLite cannot order by DateTimeOffset.
        (await db.Payments.AsNoTracking().Where(p => p.BusinessId == businessId && p.Status == PaymentStatus.Paid).ToListAsync(ct))
            .OrderByDescending(p => p.PaidAt).ToList();
}

public sealed class CallLogRepository(OnBazrDbContext db) : ICallLogRepository
{
    public async Task AddAsync(CallLog call, CancellationToken ct) => await db.CallLogs.AddAsync(call, ct);

    public async Task<IReadOnlyList<CallLog>> ListForBusinessAsync(Guid businessId, CancellationToken ct) =>
        // Sorted here because SQLite cannot order by DateTimeOffset.
        (await db.CallLogs.AsNoTracking().Where(c => c.BusinessId == businessId).ToListAsync(ct))
            .OrderByDescending(c => c.CalledOn).ToList();
}

public sealed class OtpRepository(OnBazrDbContext db) : IOtpRepository
{
    public async Task AddAsync(EmailOtp otp, CancellationToken ct) => await db.EmailOtps.AddAsync(otp, ct);

    public Task<EmailOtp?> GetLatestAsync(string email, CancellationToken ct) =>
        db.EmailOtps.Where(o => o.Email == email).OrderByDescending(o => o.ExpiresAt).FirstOrDefaultAsync(ct);

    public Task<int> CountIssuedSinceAsync(string email, DateTimeOffset since, CancellationToken ct)
    {
        var expiresAfter = since + EmailOtp.Lifetime;
        return db.EmailOtps.CountAsync(o => o.Email == email && o.ExpiresAt >= expiresAfter, ct);
    }
}

public sealed class CategoryRepository(OnBazrDbContext db) : ICategoryRepository
{
    public async Task<IReadOnlyList<Category>> ListAsync(CancellationToken ct) =>
        await db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
    public Task<Category?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
}

public sealed class BusinessRepository(OnBazrDbContext db, string baseDomain, bool pathSites, string? pathBaseUrl = null) : IBusinessRepository
{
    public async Task AddAsync(Business business, CancellationToken ct) => await db.Businesses.AddAsync(business, ct);

    public Task<bool> SubdomainExistsAsync(string subdomain, CancellationToken ct) =>
        db.Businesses.AnyAsync(b => b.Subdomain == subdomain, ct);

    public Task<Business?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Businesses.Include(b => b.Members).FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task<string?> ResolveLiveSubdomainAsync(string? subdomain, string? customDomain, DateTimeOffset now, CancellationToken ct)
    {
        var sub = subdomain?.Trim().ToLowerInvariant();
        var dom = customDomain?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(sub) && string.IsNullOrEmpty(dom)) return null;
        return await db.Businesses.AsNoTracking()
            .Where(b => b.HostingMode == HostingMode.Hosted && b.Status == BusinessStatus.Active && b.PaidUntil > now &&
                        ((sub != null && b.Subdomain == sub) || (dom != null && b.CustomDomain == dom)))
            .Select(b => b.Subdomain).FirstOrDefaultAsync(ct);
    }

    public async Task RemoveAsync(Business business, CancellationToken ct)
    {
        // Payments and orders are kept by foreign keys, so they go first. Team logins go with the business.
        db.Orders.RemoveRange(await db.Orders.Where(o => o.BusinessId == business.Id).ToListAsync(ct));
        db.Payments.RemoveRange(await db.Payments.Where(p => p.BusinessId == business.Id).ToListAsync(ct));
        db.Businesses.Remove(business);
    }

    public async Task<IReadOnlyList<Business>> ListActivePaidAsync(CancellationToken ct) =>
        await db.Businesses.Where(b => b.Status == BusinessStatus.Active && b.PaidUntil != null).ToListAsync(ct);

    public Task<Business?> GetBySubdomainAsync(string subdomain, CancellationToken ct) =>
        db.Businesses.Include(b => b.Members).FirstOrDefaultAsync(b => b.Subdomain == subdomain, ct);

    public async Task<IReadOnlyList<LiveSite>> ListLiveHostedAsync(DateTimeOffset now, CancellationToken ct)
    {
        var rows = await db.Businesses.AsNoTracking()
            .Where(b => b.HostingMode == HostingMode.Hosted && b.Status == BusinessStatus.Active && b.PaidUntil > now)
            .Select(b => new { b.Subdomain, b.SiteUpdatedAt }).ToListAsync(ct);
        return rows.OrderBy(r => r.Subdomain).Select(r => new LiveSite(r.Subdomain, r.SiteUpdatedAt)).ToList();
    }

    public async Task<IReadOnlyList<ManagedBusiness>> ListForUserAsync(Guid userId, bool isStaff, CancellationToken ct)
    {
        var q = db.Businesses.AsNoTracking().Where(b => isStaff || b.OwnerUserId == userId || b.Members.Any(m => m.UserId == userId));
        var rows = await q.OrderBy(b => b.Name).Take(500).Select(b => new
        {
            b.Id, b.Name, b.Subdomain, b.Status, b.PaidUntil, b.SiteSource, b.TemplateId, b.HostingMode,
            CategorySlug = db.Categories.Where(c => c.Id == b.CategoryId).Select(c => c.Slug).First()
        }).ToListAsync(ct);
        // The real payment date comes from the payment records (dates are compared in memory because SQLite stores them as numbers).
        var ids = rows.Select(r => r.Id).ToList();
        var paidDates = (await db.Payments.AsNoTracking()
                .Where(p => ids.Contains(p.BusinessId) && p.PaidAt != null)
                .Select(p => new { p.BusinessId, p.PaidAt }).ToListAsync(ct))
            .GroupBy(p => p.BusinessId).ToDictionary(g => g.Key, g => g.Max(p => p.PaidAt));
        return rows.Select(r => new ManagedBusiness(r.Id, r.Name, r.Subdomain, r.Status.ToString(), r.PaidUntil,
            r.SiteSource.ToString(), r.TemplateId, r.HostingMode.ToString(), r.CategorySlug,
            paidDates.TryGetValue(r.Id, out var paidOn) ? paidOn : null)).ToList();
    }

    public async Task<PagedResult<BusinessSummary>> SearchAsync(
        BusinessSearchCriteria c, DateTimeOffset now, CancellationToken ct)
    {
        var q = db.Businesses.AsNoTracking()
            .Where(b => b.Status == BusinessStatus.Active && b.PaidUntil > now);

        if (!string.IsNullOrWhiteSpace(c.Area))
        {
            var area = c.Area.Trim();
            q = q.Where(b => b.Area.Contains(area));
        }
        if (!string.IsNullOrWhiteSpace(c.CategorySlug))
        {
            var slug = c.CategorySlug.Trim().ToLowerInvariant();
            q = q.Where(b => db.Categories.Any(cat => cat.Id == b.CategoryId && cat.Slug == slug));
        }
        if (!string.IsNullOrWhiteSpace(c.PaymentOption))
        {
            var pay = c.PaymentOption.Trim();
            q = q.Where(b => b.PaymentOptions.Contains(pay));
        }
        if (c.MaxPrice is { } max) q = q.Where(b => b.PriceFrom == null || b.PriceFrom <= max);

        foreach (var word in Terms(c.Query))
        {
            var w = word;
            q = q.Where(b => b.Name.Contains(w) || b.Tagline.Contains(w) || b.Area.Contains(w) ||
                             b.Keywords.Any(k => k.Contains(w)));
        }

        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(b => b.Name)
            .Skip((c.Page - 1) * c.PageSize).Take(c.PageSize)
            .Select(b => new
            {
                b.Id, b.Name, b.Subdomain, b.Area, b.Tagline, b.PaymentOptions, b.PriceFrom, b.PriceTo,
                b.HostingMode, b.CustomDomain, b.ExternalUrl,
                CategorySlug = db.Categories.Where(cat => cat.Id == b.CategoryId).Select(cat => cat.Slug).First()
            }).ToListAsync(ct);

        var items = rows.Select(r => new BusinessSummary(
            r.Id, r.Name, r.Subdomain, r.CategorySlug, r.Area, r.Tagline, r.PaymentOptions,
            r.PriceFrom, r.PriceTo,
            r.HostingMode == HostingMode.ListingOnly ? r.ExternalUrl
                : r.CustomDomain is not null ? $"https://{r.CustomDomain}"
                : pathSites ? $"{(string.IsNullOrWhiteSpace(pathBaseUrl) ? $"https://{baseDomain}" : pathBaseUrl.TrimEnd('/'))}/sites/{r.Subdomain}/"
                : $"https://{r.Subdomain}.{baseDomain}")).ToList();

        return new PagedResult<BusinessSummary>(items, total, c.Page, c.PageSize);
    }

    private static IEnumerable<string> Terms(string? query) =>
        (query ?? "").ToLowerInvariant()
            .Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 2).Take(6);
}
