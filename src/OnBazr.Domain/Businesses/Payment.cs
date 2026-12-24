using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

public enum PaymentStatus { Created = 0, Paid = 1 }

/// <summary>
/// One attempt to pay a business's annual fee online. It is created when the order is made and marked paid only after the
/// payment provider confirms it, so a payment can be applied to a business once and only once.
/// </summary>
public class Payment : Entity
{
    private Payment() { }

    public Guid BusinessId { get; private set; }
    public Guid PaidByUserId { get; private set; }
    /// <summary>Amount in paise (1 rupee = 100 paise), including GST. Fixed by the server, never taken from the browser.</summary>
    public long AmountPaise { get; private set; }
    public string Currency { get; private set; } = "INR";
    public string Provider { get; private set; } = "";
    public string ProviderOrderId { get; private set; } = "";
    public string? ProviderPaymentId { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.Created;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    public static Payment Create(Guid businessId, Guid paidBy, long amountPaise, string provider, string orderId, DateTimeOffset now)
    {
        if (amountPaise <= 0) throw new DomainException("The amount must be more than zero.");
        if (string.IsNullOrWhiteSpace(orderId)) throw new DomainException("The payment provider gave no order id.");
        return new Payment
        {
            BusinessId = businessId, PaidByUserId = paidBy, AmountPaise = amountPaise,
            Provider = provider, ProviderOrderId = orderId, CreatedAt = now
        };
    }

    public bool IsPaid => Status == PaymentStatus.Paid;

    public void MarkPaid(string? providerPaymentId, DateTimeOffset now)
    {
        if (IsPaid) throw new DomainException("This payment was already recorded.");
        Status = PaymentStatus.Paid;
        ProviderPaymentId = providerPaymentId;
        PaidAt = now;
    }
}
