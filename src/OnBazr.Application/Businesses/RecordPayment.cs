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

        if (!business.CanTakePayment(clock.UtcNow))
            return Result<PaymentRecorded>.Fail(ErrorKind.Conflict, PaymentRules.TooEarly(business));

        business.RecordAnnualPayment(clock.UtcNow);
        await payments.AddAsync(Payment.CreateOffline(business.Id, caller.Id, fee.BasePaise, fee.GstPercent, clock.UtcNow), ct);
        await uow.SaveChangesAsync(ct);   // the year and its payment record are saved together
        return Result<PaymentRecorded>.Ok(new PaymentRecorded(business.PaidUntil!.Value));
    }
}
