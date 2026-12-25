using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

public sealed record CallEntry(Guid Id, string CalledBy, DateTimeOffset CalledOn, string Phone, string Remark);
public sealed record NoticeSent(string SentTo, bool Delivered);

/// <summary>OnBazr staff write down a call they made to a business.</summary>
public sealed class AddCallHandler(
    IBusinessRepository businesses, IUserRepository users, ICallLogRepository calls, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<CallEntry>> HandleAsync(Guid businessId, string? phone, string? remark, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role is not (UserRole.Admin or UserRole.Manager))
            return Result<CallEntry>.Fail(ErrorKind.Forbidden, "Only admins and managers can record calls.");
        var note = (remark ?? "").Trim();
        var number = (phone ?? "").Trim();
        if (note.Length is 0 or > 1000) return Result<CallEntry>.Fail(ErrorKind.Validation, "Write a remark of up to 1000 characters.");
        if (number.Length > 20 || number.Any(c => !char.IsAsciiDigit(c) && c is not ('+' or ' ' or '-')))
            return Result<CallEntry>.Fail(ErrorKind.Validation, "Enter a phone number with digits, spaces, + or - only.");
        if (await businesses.GetByIdAsync(businessId, ct) is null) return Result<CallEntry>.Fail(ErrorKind.NotFound, "Business not found.");
        var user = await users.GetByIdAsync(caller.Id, ct);
        if (user is not { IsActive: true }) return Result<CallEntry>.Fail(ErrorKind.Forbidden, "Your account is not active.");

        var name = string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email : user.DisplayName;
        var call = CallLog.Create(businessId, user.Id, name, number, note, clock.UtcNow);
        await calls.AddAsync(call, ct);
        await uow.SaveChangesAsync(ct);
        return Result<CallEntry>.Ok(new CallEntry(call.Id, call.CalledBy, call.CalledOn, call.Phone, call.Remark));
    }
}

/// <summary>The calls made to a business, newest first. Staff only: remarks are internal notes.</summary>
public sealed class ListCallsHandler(ICallLogRepository calls)
{
    public async Task<Result<IReadOnlyList<CallEntry>>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role is not (UserRole.Admin or UserRole.Manager))
            return Result<IReadOnlyList<CallEntry>>.Fail(ErrorKind.Forbidden, "Only admins and managers can see call records.");
        var list = await calls.ListForBusinessAsync(businessId, ct);
        return Result<IReadOnlyList<CallEntry>>.Ok(list.Select(c => new CallEntry(c.Id, c.CalledBy, c.CalledOn, c.Phone, c.Remark)).ToList());
    }
}

/// <summary>Staff email a message to the owner of a business. The address is always the owner's own login.</summary>
public sealed class SendNotificationHandler(IBusinessRepository businesses, IUserRepository users, IEmailSender email)
{
    public async Task<Result<NoticeSent>> HandleAsync(Guid businessId, string? subject, string? message, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role is not (UserRole.Admin or UserRole.Manager))
            return Result<NoticeSent>.Fail(ErrorKind.Forbidden, "Only admins and managers can email businesses.");
        var title = (subject ?? "").Trim();
        var body = (message ?? "").Trim();
        if (title.Length is 0 or > 120) return Result<NoticeSent>.Fail(ErrorKind.Validation, "Write a subject of up to 120 characters.");
        if (body.Length is 0 or > 2000) return Result<NoticeSent>.Fail(ErrorKind.Validation, "Write a message of up to 2000 characters.");
        var business = await businesses.GetByIdAsync(businessId, ct);
        if (business is null) return Result<NoticeSent>.Fail(ErrorKind.NotFound, "Business not found.");
        var owner = business.OwnerUserId is { } id ? await users.GetByIdAsync(id, ct) : null;
        if (owner is not { IsActive: true } || string.IsNullOrWhiteSpace(owner.Email))
            return Result<NoticeSent>.Fail(ErrorKind.Conflict, "This shop has no owner login with an email address to send to.");

        try { await email.SendNoticeAsync(owner.Email, title, body, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result<NoticeSent>.Fail(ErrorKind.Validation, "The email could not be sent. Check the email settings, then try again.");
        }
        return Result<NoticeSent>.Ok(new NoticeSent(owner.Email, email.DeliversMail));
    }
}
