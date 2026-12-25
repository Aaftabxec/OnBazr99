using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

public sealed record PaymentRecorded(DateTimeOffset PaidUntil);

/// <summary>
/// Staff record the annual fee collected offline (Rs 5,000 + GST); this makes the listing live for a year.
/// A payment record is kept too, so the shop can get an invoice for it.
/// </summary>
public sealed class RecordPaymentHandler(IBusinessRepository businesses, IPaymentRepository payments, AnnualFee fee, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<PaymentRecorded>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role is not (UserRole.Admin or UserRole.Manager))
            return Result<PaymentRecorded>.Fail(ErrorKind.Forbidden, "Only admins and managers can record payments.");
        var business = await businesses.GetByIdAsync(businessId, ct);
        if (business is null) return Result<PaymentRecorded>.Fail(ErrorKind.NotFound, "Business not found.");
        if (PaymentRules.WhyNotNow(business, clock.UtcNow) is { } notNow) return Result<PaymentRecorded>.Fail(ErrorKind.Conflict, notNow);

        business.RecordAnnualPayment(clock.UtcNow);
        await payments.AddAsync(Payment.CreateOffline(business.Id, caller.Id, fee.BasePaise, fee.GstPercent, clock.UtcNow), ct);
        await uow.SaveChangesAsync(ct);   // the year and its payment record are saved together
        return Result<PaymentRecorded>.Ok(new PaymentRecorded(business.PaidUntil!.Value));
    }
}

/// <summary>
/// Staff email a shop's owner that the shop is waiting for its yearly payment to go live.
/// Only for shops that are not live, and not more than once every few minutes per shop so it cannot be spammed.
/// </summary>
public sealed class SendPaymentWaitingReminderHandler(
    IBusinessRepository businesses, IUserRepository users, IEmailSender email, IClock clock)
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, DateTimeOffset> LastSent = new();
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(10);

    public async Task<Result<ReminderSent>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role is not (UserRole.Admin or UserRole.Manager))
            return Result<ReminderSent>.Fail(ErrorKind.Forbidden, "Only admins and managers can send payment reminders.");
        var business = await businesses.GetByIdAsync(businessId, ct);
        if (business is null) return Result<ReminderSent>.Fail(ErrorKind.NotFound, "Business not found.");
        var now = clock.UtcNow;
        if (business.IsLive(now)) return Result<ReminderSent>.Fail(ErrorKind.Conflict, "This website is already live, so it is not waiting for payment.");
        if (business.Status == BusinessStatus.Suspended) return Result<ReminderSent>.Fail(ErrorKind.Conflict, "This website is suspended, so no payment reminder was sent.");

        var owner = business.OwnerUserId is { } id ? await users.GetByIdAsync(id, ct) : null;
        if (owner is not { IsActive: true } || string.IsNullOrWhiteSpace(owner.Email))
            return Result<ReminderSent>.Fail(ErrorKind.Conflict, "This shop has no owner login with an email address to send to.");

        if (LastSent.TryGetValue(business.Id, out var last) && now - last < Cooldown)
            return Result<ReminderSent>.Fail(ErrorKind.Conflict, "A reminder was just sent to this owner. Please wait a few minutes before sending another.");

        try { await email.SendPaymentWaitingAsync(owner.Email, business.Name, business.Id, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The mail server's own words (for example "authentication required") tell staff what to fix; one short line only.
            var why = new string((ex.GetBaseException().Message.Split('\n')[0]).Where(c => !char.IsControl(c)).ToArray());
            if (why.Length > 200) why = why[..200];
            return Result<ReminderSent>.Fail(ErrorKind.Validation, $"The email could not be sent. {why} Check the email settings, then try again.");
        }
        // A reminder that was only written to the development log was not delivered, so it does not start the wait.
        if (email.DeliversMail) LastSent[business.Id] = now;
        return Result<ReminderSent>.Ok(new ReminderSent(owner.Email, owner.DisplayName, email.DeliversMail));
    }
}

/// <summary>Who a payment reminder went to, and whether it really left the server.</summary>
public sealed record ReminderSent(string SentTo, string OwnerName, bool Delivered);

/// <summary>An admin removes a business from OnBazr for good, with its orders, payment records, logins and site files.</summary>
public sealed class RemoveBusinessHandler(
    IBusinessRepository businesses, OnBazr.Application.Sites.ISiteStorage storage, IUnitOfWork uow)
{
    public async Task<Result<bool>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role != UserRole.Admin) return Result<bool>.Fail(ErrorKind.Forbidden, "Only an admin can remove a business.");
        var business = await businesses.GetByIdAsync(businessId, ct);
        if (business is null) return Result<bool>.Fail(ErrorKind.NotFound, "Business not found.");
        var subdomain = business.Subdomain;

        await businesses.RemoveAsync(business, ct);
        await uow.SaveChangesAsync(ct);   // the database goes first; if it fails nothing is lost
        try { await storage.DeleteAllAsync(subdomain, ct); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* leftover files are harmless and not served */ }
        return Result<bool>.Ok(true);
    }
}
