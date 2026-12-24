using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

public sealed record PaymentRecorded(DateTimeOffset PaidUntil);

/// <summary>Staff record the annual fee collected offline (Rs 5,000 + GST); this makes the listing live for a year.</summary>
public sealed class RecordPaymentHandler(IBusinessRepository businesses, IClock clock, IUnitOfWork uow)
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
        await uow.SaveChangesAsync(ct);
        return Result<PaymentRecorded>.Ok(new PaymentRecorded(business.PaidUntil!.Value));
    }
}
