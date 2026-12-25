using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

public enum PaymentStatus { Created = 0, Paid = 1 }

/// <summary>
/// One payment of a business's annual fee, online or recorded by staff. An online one is created when the order is made and
/// marked paid only after the payment provider confirms it, so a payment is applied to a business once and only once.
/// </summary>
public class Payment : Entity
{
    public const string OfflineProvider = "offline";

    private Payment() { }

    public Guid BusinessId { get; private set; }
    public Guid PaidByUserId { get; private set; }
    /// <summary>Amount in paise (1 rupee = 100 paise), including GST. Fixed by the server, never taken from the browser.</summary>
    public long AmountPaise { get; private set; }
    /// <summary>The part of the amount before GST, and the GST rate that applied. Kept so an invoice never changes when the fee does.</summary>
    public long BasePaise { get; private set; }
    public int GstPercent { get; private set; }
    public string Currency { get; private set; } = "INR";
    public string Provider { get; private set; } = "";
    public string ProviderOrderId { get; private set; } = "";
    public string? ProviderPaymentId { get; private set; }
    public PaymentStatus Status { get; private set; } = PaymentStatus.Created;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    public long GstPaise => AmountPaise - BasePaise;

    /// <summary>Short number printed on the invoice. Not a government sequence number.</summary>
    public string InvoiceNumber => $"OB-{(PaidAt ?? CreatedAt).Year}-{Id.ToString("N")[..6].ToUpperInvariant()}";

    public static Payment Create(
        Guid businessId, Guid paidBy, long basePaise, int gstPercent, string provider, string orderId, DateTimeOffset now)
    {
        if (basePaise <= 0) throw new DomainException("The amount must be more than zero.");
        if (gstPercent is < 0 or > 100) throw new DomainException("Bad GST rate.");
        if (string.IsNullOrWhiteSpace(orderId)) throw new DomainException("The payment provider gave no order id.");
        return new Payment
        {
            BusinessId = businessId, PaidByUserId = paidBy, BasePaise = basePaise, GstPercent = gstPercent,
            AmountPaise = basePaise + basePaise * gstPercent / 100,
            Provider = provider, ProviderOrderId = orderId, CreatedAt = now
        };
    }

    /// <summary>A payment staff collected outside the system. It is paid from the start.</summary>
    public static Payment CreateOffline(Guid businessId, Guid recordedBy, long basePaise, int gstPercent, DateTimeOffset now)
    {
        var p = Create(businessId, recordedBy, basePaise, gstPercent, OfflineProvider, "offline-" + Guid.NewGuid().ToString("N"), now);
        p.MarkPaid(null, now);
        return p;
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
