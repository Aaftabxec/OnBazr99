using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

/// <summary>The yearly fee: a base price plus GST. All amounts are in paise.</summary>
public sealed record AnnualFee(long BasePaise = 500_000, int GstPercent = 18)
{
    public long GstPaise => BasePaise * GstPercent / 100;
    public long TotalPaise => BasePaise + GstPaise;
}

public sealed record PaymentQuote(bool Enabled, long BasePaise, long GstPaise, long TotalPaise, string Currency);
public sealed record OnlineOrder(string OrderId, string KeyId, long AmountPaise, string Currency, string BusinessName, string Provider);

public static class WebhookSignature
{
    /// <summary>Razorpay signs the exact body it sends with HMAC-SHA256 and the webhook secret, as lowercase hex.</summary>
    public static bool IsValid(string secret, byte[] body, string? signature)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(signature)) return false;
        var expected = Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(secret), body)).ToLowerInvariant();
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.ASCII.GetBytes(expected), System.Text.Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant()));
    }
}

internal static class PaymentRules
{
    public const string Currency = "INR";

    /// <summary>The owner and OnBazr staff can pay for a shop. Other team logins cannot.</summary>
    public static bool MayPay(Business b, CurrentUser caller) =>
        b.CanManageTeam(caller.Id, TeamAccess.IsStaff(caller));

    /// <summary>
    /// A year is paid for once. The next payment is possible only when there is none yet or the paid year has ended,
    /// so a double click or a second payment cannot pile years up. Null means payment is open.
    /// </summary>
    public static string? WhyNotNow(Business b, DateTimeOffset now) =>
        b.PaidUntil is { } until && until > now
            ? $"This website is already paid until {until.UtcDateTime:d MMM yyyy, HH:mm} UTC. You can renew from that time."
            : null;
}

public sealed class GetPaymentQuoteHandler(IBusinessRepository businesses, IPaymentGateway gateway, AnnualFee fee)
{
    public async Task<Result<PaymentQuote>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<PaymentQuote>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!PaymentRules.MayPay(b, caller)) return Result<PaymentQuote>.Fail(ErrorKind.Forbidden, "Only the owner can pay for this business.");
        return Result<PaymentQuote>.Ok(new(gateway.IsEnabled, fee.BasePaise, fee.GstPaise, fee.TotalPaise, PaymentRules.Currency));
    }
}

public sealed class StartOnlinePaymentHandler(
    IBusinessRepository businesses, IPaymentRepository payments, IPaymentGateway gateway, AnnualFee fee, IClock clock, IUnitOfWork uow)
{
    /// <summary>Creates a payment order for the fixed annual fee. The browser then opens the provider's checkout with it.</summary>
    public async Task<Result<OnlineOrder>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<OnlineOrder>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!PaymentRules.MayPay(b, caller)) return Result<OnlineOrder>.Fail(ErrorKind.Forbidden, "Only the owner can pay for this business.");
        if (PaymentRules.WhyNotNow(b, clock.UtcNow) is { } notNow) return Result<OnlineOrder>.Fail(ErrorKind.Conflict, notNow);
        if (!gateway.IsEnabled)
            return Result<OnlineOrder>.Fail(ErrorKind.Validation, "Online payment is not set up yet. Pay as the OnBazr team told you.");

        var receipt = "ob-" + Guid.NewGuid().ToString("N")[..12];
        GatewayOrder order;
        try { order = await gateway.CreateOrderAsync(fee.TotalPaise, PaymentRules.Currency, receipt, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result<OnlineOrder>.Fail(ErrorKind.Validation, "The payment service did not answer. Please try again in a moment.");
        }
        try
        {
            var payment = Payment.Create(b.Id, caller.Id, fee.BasePaise, fee.GstPercent, gateway.ProviderName, order.Id, clock.UtcNow);
            await payments.AddAsync(payment, ct);
            await uow.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result<OnlineOrder>.Fail(ErrorKind.Validation, ex.Message);
        }
        return Result<OnlineOrder>.Ok(new(order.Id, gateway.PublicKey, fee.TotalPaise, PaymentRules.Currency, b.Name, gateway.ProviderName));
    }
}

public sealed class ConfirmOnlinePaymentHandler(
    IBusinessRepository businesses, IPaymentRepository payments, IPaymentGateway gateway, IClock clock, IUnitOfWork uow)
{
    /// <summary>
    /// Asks the provider whether the order is paid. Only then is the year added and the business made live.
    /// Safe to call again: a payment already recorded just reports the current date.
    /// </summary>
    public async Task<Result<PaymentRecorded>> HandleAsync(Guid businessId, string orderId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<PaymentRecorded>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!PaymentRules.MayPay(b, caller)) return Result<PaymentRecorded>.Fail(ErrorKind.Forbidden, "Only the owner can pay for this business.");

        var payment = string.IsNullOrWhiteSpace(orderId) ? null : await payments.GetByOrderIdAsync(orderId.Trim(), ct);
        // The order must be one we made, for this business.
        if (payment is null || payment.BusinessId != b.Id)
            return Result<PaymentRecorded>.Fail(ErrorKind.NotFound, "We could not find that payment.");
        return await ApplyAsync(b, payment, ct);
    }

    /// <summary>
    /// Called by the provider's webhook, so there is no signed-in user. The webhook's signature is checked before this runs,
    /// and the provider is asked about the order again here, so the webhook body itself is never trusted for the amount or status.
    /// </summary>
    public async Task<Result<PaymentRecorded>> HandleWebhookAsync(string orderId, CancellationToken ct)
    {
        var payment = string.IsNullOrWhiteSpace(orderId) ? null : await payments.GetByOrderIdAsync(orderId.Trim(), ct);
        if (payment is null) return Result<PaymentRecorded>.Fail(ErrorKind.NotFound, "Unknown order.");
        var b = await businesses.GetByIdAsync(payment.BusinessId, ct);
        if (b is null) return Result<PaymentRecorded>.Fail(ErrorKind.NotFound, "Business not found.");
        return await ApplyAsync(b, payment, ct);
    }

    private async Task<Result<PaymentRecorded>> ApplyAsync(Business b, Payment payment, CancellationToken ct)
    {
        if (payment.IsPaid && b.PaidUntil is { } already)
            return Result<PaymentRecorded>.Ok(new(already));

        GatewayOrderStatus status;
        try { status = await gateway.GetOrderAsync(payment.ProviderOrderId, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result<PaymentRecorded>.Fail(ErrorKind.Validation, "We could not reach the payment service. Press the button again in a moment.");
        }
        if (!status.Paid || status.AmountPaidPaise < payment.AmountPaise)
            return Result<PaymentRecorded>.Fail(ErrorKind.Validation, "The payment has not gone through yet. If money left your account, wait a minute and check again.");

        try
        {
            payment.MarkPaid(status.PaymentId, clock.UtcNow);
            b.RecordAnnualPayment(clock.UtcNow);
            await uow.SaveChangesAsync(ct);   // the payment and the new date are saved together
        }
        catch (DomainException ex)
        {
            return Result<PaymentRecorded>.Fail(ErrorKind.Conflict, ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Two confirmations at once: the second one fails here and the first has already applied the year.
            return Result<PaymentRecorded>.Fail(ErrorKind.Conflict, "This payment is already being recorded. Reload the page.");
        }
        return Result<PaymentRecorded>.Ok(new(b.PaidUntil!.Value));
    }
}
