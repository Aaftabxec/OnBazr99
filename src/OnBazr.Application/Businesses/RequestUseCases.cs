using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

public sealed record SubmitRequestCommand(
    string Name, string Subdomain, Guid CategoryId, string Area, string Tagline,
    HostingMode HostingMode, string? ExternalUrl, string? Message);

public sealed record ReviewRequestCommand(string? Note);

public sealed record BusinessRequestDto(
    Guid Id, string Name, string Subdomain, Guid CategoryId, string Area, string Tagline, string HostingMode,
    string? ExternalUrl, string Message, string Status, string ReviewNote, DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt, Guid? BusinessId, string? RequesterEmail, string? RequesterName);

internal static class RequestRules
{
    /// <summary>Search matches keywords, so a new shop starts with the words of its name and tagline. The owner can edit them.</summary>
    public static IReadOnlyList<string> StartingKeywords(BusinessRequest r) =>
        $"{r.Name} {r.Tagline}".Split([' ', ',', '.', ';', ':', '-', '/', '&', '(', ')', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim().ToLowerInvariant())
            .Where(w => w.Length >= 2)
            .Distinct()
            .Take(Business.MaxKeywords)
            .ToList();

    public static bool IsStaff(CurrentUser caller) => caller.Role is UserRole.Admin or UserRole.Manager;

    public static BusinessRequestDto ToDto(BusinessRequest r, User? requester, bool showRequester) => new(
        r.Id, r.Name, r.Subdomain, r.CategoryId, r.Area, r.Tagline, r.HostingMode.ToString(), r.ExternalUrl, r.Message,
        r.Status.ToString(), r.ReviewNote, r.CreatedAt, r.ReviewedAt, r.BusinessId,
        showRequester ? requester?.Email : null, showRequester ? requester?.DisplayName : null);
}

/// <summary>Any signed-in person can ask to have their business listed. Nothing goes live from this step.</summary>
public sealed class SubmitRequestHandler(
    IBusinessRequestRepository requests, IBusinessRepository businesses, ICategoryRepository categories,
    IClock clock, IUnitOfWork uow)
{
    public async Task<Result<BusinessRequestDto>> HandleAsync(SubmitRequestCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        if (await categories.GetByIdAsync(cmd.CategoryId, ct) is null)
            return Result<BusinessRequestDto>.Fail(ErrorKind.Validation, "Choose a category.");
        if (await requests.CountOpenForUserAsync(caller.Id, ct) >= BusinessRequest.MaxOpenPerUser)
            return Result<BusinessRequestDto>.Fail(ErrorKind.Validation,
                $"You already have {BusinessRequest.MaxOpenPerUser} requests waiting. Wait for the OnBazr team to answer them first.");
        try
        {
            var request = BusinessRequest.Create(
                caller.Id, cmd.Name, cmd.Subdomain, cmd.CategoryId, cmd.Area, cmd.Tagline,
                cmd.HostingMode, cmd.ExternalUrl, cmd.Message, clock.UtcNow);
            if (await businesses.SubdomainExistsAsync(request.Subdomain, ct) ||
                await requests.OpenSubdomainExistsAsync(request.Subdomain, ct))
                return Result<BusinessRequestDto>.Fail(ErrorKind.Conflict, "That web address is already taken. Choose another.");
            await requests.AddAsync(request, ct);
            await uow.SaveChangesAsync(ct);
            return Result<BusinessRequestDto>.Ok(RequestRules.ToDto(request, null, false));
        }
        catch (DomainException ex)
        {
            return Result<BusinessRequestDto>.Fail(ErrorKind.Validation, ex.Message);
        }
    }
}

/// <summary>People see their own requests. Staff see everyone's, with who asked.</summary>
public sealed class ListRequestsHandler(IBusinessRequestRepository requests, IUserRepository users)
{
    public async Task<IReadOnlyList<BusinessRequestDto>> HandleAsync(CurrentUser caller, CancellationToken ct)
    {
        var staff = RequestRules.IsStaff(caller);
        var items = staff ? await requests.ListAllAsync(ct) : await requests.ListForUserAsync(caller.Id, ct);
        var byId = staff
            ? (await users.GetByIdsAsync(items.Select(i => i.RequesterUserId).Distinct().ToList(), ct)).ToDictionary(u => u.Id)
            : [];
        return items.Select(r => RequestRules.ToDto(r, byId.GetValueOrDefault(r.RequesterUserId), staff)).ToList();
    }
}

public sealed class ApproveRequestHandler(
    IBusinessRequestRepository requests, IBusinessRepository businesses, ICategoryRepository categories,
    IUserRepository users, IClock clock, IUnitOfWork uow)
{
    /// <summary>Creates the business, waiting for payment, with the requester as its owner. Staff then record the payment to make it live.</summary>
    public async Task<Result<BusinessRequestDto>> HandleAsync(Guid requestId, ReviewRequestCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        if (!RequestRules.IsStaff(caller))
            return Result<BusinessRequestDto>.Fail(ErrorKind.Forbidden, "Only admins and managers can review requests.");
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<BusinessRequestDto>.Fail(ErrorKind.NotFound, "Request not found.");
        if (!request.IsOpen) return Result<BusinessRequestDto>.Fail(ErrorKind.Conflict, "This request was already reviewed.");
        var requester = await users.GetByIdAsync(request.RequesterUserId, ct);
        if (requester is null || !requester.IsActive)
            return Result<BusinessRequestDto>.Fail(ErrorKind.Validation, "The person who asked no longer has an active account.");
        if (await categories.GetByIdAsync(request.CategoryId, ct) is null)
            return Result<BusinessRequestDto>.Fail(ErrorKind.Validation, "The category no longer exists. Reject this request and ask them to send it again.");
        if (await businesses.SubdomainExistsAsync(request.Subdomain, ct))
            return Result<BusinessRequestDto>.Fail(ErrorKind.Conflict, "That web address was taken by another business. Reject this request and tell them to pick another.");

        try
        {
            var listing = request.HostingMode == HostingMode.ListingOnly;
            var business = Business.Register(
                request.Name, request.Subdomain, request.CategoryId, request.Area, request.Tagline, RequestRules.StartingKeywords(request),
                listing ? SiteSource.External : SiteSource.Template, request.HostingMode, request.ExternalUrl, clock.UtcNow);
            business.AssignOwner(requester.Id);
            await businesses.AddAsync(business, ct);
            request.Approve(business.Id, cmd.Note, clock.UtcNow);
            await uow.SaveChangesAsync(ct);   // the business and the approval are saved together
            return Result<BusinessRequestDto>.Ok(RequestRules.ToDto(request, requester, true));
        }
        catch (DomainException ex)
        {
            return Result<BusinessRequestDto>.Fail(ErrorKind.Validation, ex.Message);
        }
    }
}

public sealed class RejectRequestHandler(
    IBusinessRequestRepository requests, IUserRepository users, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<BusinessRequestDto>> HandleAsync(Guid requestId, ReviewRequestCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        if (!RequestRules.IsStaff(caller))
            return Result<BusinessRequestDto>.Fail(ErrorKind.Forbidden, "Only admins and managers can review requests.");
        var request = await requests.GetByIdAsync(requestId, ct);
        if (request is null) return Result<BusinessRequestDto>.Fail(ErrorKind.NotFound, "Request not found.");
        try
        {
            request.Reject(cmd.Note, clock.UtcNow);
        }
        catch (DomainException ex)
        {
            return Result<BusinessRequestDto>.Fail(
                ex.Message.StartsWith("This request") ? ErrorKind.Conflict : ErrorKind.Validation, ex.Message);
        }
        await uow.SaveChangesAsync(ct);
        return Result<BusinessRequestDto>.Ok(RequestRules.ToDto(request, await users.GetByIdAsync(request.RequesterUserId, ct), true));
    }
}
