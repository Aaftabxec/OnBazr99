using OnBazr.Application.Abstractions;
using OnBazr.Application.Auth;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

public sealed record ManagedBusiness(
    Guid Id, string Name, string Subdomain, string Status, DateTimeOffset? PaidUntil, string SiteSource, string? TemplateId,
    string HostingMode, string CategorySlug, DateTimeOffset? PaidOn = null);   // PaidOn: when the latest payment was made

public sealed class ListMyBusinessesHandler(IBusinessRepository businesses)
{
    public Task<IReadOnlyList<ManagedBusiness>> HandleAsync(CurrentUser caller, CancellationToken ct) =>
        businesses.ListForUserAsync(caller.Id, caller.Role is OnBazr.Domain.Users.UserRole.Admin or OnBazr.Domain.Users.UserRole.Manager, ct);
}

public sealed record CategoryDto(Guid Id, string Slug, string Name);

public sealed record BusinessSummary(
    Guid Id, string Name, string Subdomain, string CategorySlug, string Area, string Tagline,
    IReadOnlyList<string> PaymentOptions, decimal? PriceFrom, decimal? PriceTo, string? Url);

public sealed record BusinessSearchCriteria(
    string? Query, string? Area, string? CategorySlug, string? PaymentOption, decimal? MaxPrice,
    int Page = 1, int PageSize = 20);

public sealed record RegisterBusinessCommand(
    string Name, string Subdomain, Guid CategoryId, string Area, string Tagline,
    IReadOnlyList<string> Keywords, IReadOnlyList<string> PaymentOptions,
    decimal? PriceFrom, decimal? PriceTo, SiteSource SiteSource, HostingMode HostingMode,
    string? ExternalUrl, string? CustomDomain, string OwnerEmail, string OwnerName, string? OwnerPassword = null);

public sealed class RegisterBusinessHandler(
    IBusinessRepository businesses, ICategoryRepository categories, IUserRepository users,
    IClock clock, IUnitOfWork uow, IPasswordHasher hasher)
{
    /// <summary>Only admins and managers may add customers.</summary>
    public async Task<Result<Guid>> HandleAsync(RegisterBusinessCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role is not (UserRole.Admin or UserRole.Manager))
            return Result<Guid>.Fail(ErrorKind.Forbidden, "Only admins and managers can add businesses.");
        if (await categories.GetByIdAsync(cmd.CategoryId, ct) is null)
            return Result<Guid>.Fail(ErrorKind.Validation, "Unknown category.");

        try
        {
            var now = clock.UtcNow;
            var sub = Subdomain.Validate(cmd.Subdomain);
            if (await businesses.SubdomainExistsAsync(sub, ct))
                return Result<Guid>.Fail(ErrorKind.Conflict, "That subdomain is already taken.");

            var business = Business.Register(
                cmd.Name, sub, cmd.CategoryId, cmd.Area, cmd.Tagline, cmd.Keywords,
                cmd.SiteSource, cmd.HostingMode, cmd.ExternalUrl, now);
            business.SetPaymentOptions(cmd.PaymentOptions);
            business.SetPriceRange(cmd.PriceFrom, cmd.PriceTo);
            if (cmd.HostingMode == HostingMode.Hosted) business.SetCustomDomain(cmd.CustomDomain);

            var owner = await users.GetByEmailAsync(cmd.OwnerEmail, ct);
            if (owner is null)
            {
                owner = User.Create(cmd.OwnerEmail, cmd.OwnerName, UserRole.Owner, now);
                var problem = PasswordRules.Apply(owner, cmd.OwnerPassword, hasher, mayReplace: false);
                if (problem is not null) return Result<Guid>.Fail(ErrorKind.Validation, problem);
                await users.AddAsync(owner, ct);
            }
            else if (owner.SelfRegistered)
            {
                // Signed up on its own and never checked: making it an owner needs a fresh password.
                var problem = PasswordRules.Apply(owner, cmd.OwnerPassword, hasher, mayReplace: false);
                if (problem is not null) return Result<Guid>.Fail(ErrorKind.Validation, problem);
            }
            business.AssignOwner(owner.Id);

            await businesses.AddAsync(business, ct);
            await uow.SaveChangesAsync(ct);
            return Result<Guid>.Ok(business.Id);
        }
        catch (DomainException ex)
        {
            return Result<Guid>.Fail(ErrorKind.Validation, ex.Message);
        }
    }
}

public sealed class SearchBusinessesHandler(IBusinessRepository businesses, IClock clock)
{
    public Task<PagedResult<BusinessSummary>> HandleAsync(BusinessSearchCriteria c, CancellationToken ct)
    {
        var page = Math.Max(1, c.Page);
        var size = Math.Clamp(c.PageSize, 1, 50);
        return businesses.SearchAsync(c with { Page = page, PageSize = size }, clock.UtcNow, ct);
    }
}

public sealed class ListCategoriesHandler(ICategoryRepository categories)
{
    public async Task<IReadOnlyList<CategoryDto>> HandleAsync(CancellationToken ct) =>
        (await categories.ListAsync(ct)).Select(c => new CategoryDto(c.Id, c.Slug, c.Name)).ToList();
}

/// <summary>What a shop owner (or staff) can see and edit under "Manage website". Name, subdomain, domain and payment status stay with staff.</summary>
public sealed record ListingDetails(
    Guid Id, string Name, string Subdomain, string Area, string Tagline,
    IReadOnlyList<string> Keywords, IReadOnlyList<string> PaymentOptions, decimal? PriceFrom, decimal? PriceTo);

public sealed record UpdateListingCommand(
    string Area, string Tagline, IReadOnlyList<string> Keywords, IReadOnlyList<string> PaymentOptions,
    decimal? PriceFrom, decimal? PriceTo);

public sealed class GetListingHandler(IBusinessRepository businesses)
{
    public async Task<Result<ListingDetails>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<ListingDetails>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, caller.Role is UserRole.Admin or UserRole.Manager))
            return Result<ListingDetails>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        return Result<ListingDetails>.Ok(ToDetails(b));
    }

    internal static ListingDetails ToDetails(Business b) =>
        new(b.Id, b.Name, b.Subdomain, b.Area, b.Tagline, b.Keywords, b.PaymentOptions, b.PriceFrom, b.PriceTo);
}

public sealed class UpdateListingHandler(IBusinessRepository businesses, IUnitOfWork uow)
{
    public async Task<Result<ListingDetails>> HandleAsync(Guid businessId, UpdateListingCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<ListingDetails>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, caller.Role is UserRole.Admin or UserRole.Manager))
            return Result<ListingDetails>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        try
        {
            b.UpdateListing(cmd.Area, cmd.Tagline);
            b.SetKeywords(cmd.Keywords);
            b.SetPaymentOptions(cmd.PaymentOptions);
            b.SetPriceRange(cmd.PriceFrom, cmd.PriceTo);
        }
        catch (DomainException ex)
        {
            return Result<ListingDetails>.Fail(ErrorKind.Validation, ex.Message);
        }
        await uow.SaveChangesAsync(ct);
        return Result<ListingDetails>.Ok(GetListingHandler.ToDetails(b));
    }
}
