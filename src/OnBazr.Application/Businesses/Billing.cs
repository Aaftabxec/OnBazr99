using System.Net;
using System.Text;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

/// <summary>Who issues the invoice. With no GST number set, the page is a payment receipt, not a tax invoice.</summary>
public sealed record InvoiceSeller(string Name = "OnBazr", string? Gstin = null, string? Address = null);

public sealed record PaymentSummary(
    Guid Id, string InvoiceNumber, DateTimeOffset PaidAt, long BasePaise, int GstPercent, long GstPaise, long TotalPaise, string Method);

internal static class BillingAccess
{
    /// <summary>The shop's owner and OnBazr staff. Team logins cannot see what the shop paid.</summary>
    public static bool MayView(Business b, CurrentUser caller) =>
        b.CanManageTeam(caller.Id, caller.Role is UserRole.Admin or UserRole.Manager);

    public static PaymentSummary ToSummary(Payment p) => new(
        p.Id, p.InvoiceNumber, p.PaidAt ?? p.CreatedAt, p.BasePaise, p.GstPercent, p.GstPaise, p.AmountPaise,
        p.Provider == Payment.OfflineProvider ? "Paid to the OnBazr team" : "Paid online");
}

public sealed class ListPaymentsHandler(IBusinessRepository businesses, IPaymentRepository payments)
{
    public async Task<Result<IReadOnlyList<PaymentSummary>>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<IReadOnlyList<PaymentSummary>>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!BillingAccess.MayView(b, caller)) return Result<IReadOnlyList<PaymentSummary>>.Fail(ErrorKind.Forbidden, "Only the owner can see payments.");
        var list = await payments.ListPaidForBusinessAsync(b.Id, ct);
        return Result<IReadOnlyList<PaymentSummary>>.Ok(list.Select(BillingAccess.ToSummary).ToList());
    }
}

public sealed class GetInvoiceHandler(IBusinessRepository businesses, IPaymentRepository payments, InvoiceSeller seller)
{
    /// <summary>The invoice for one paid payment, as a printable HTML page.</summary>
    public async Task<Result<string>> HandleAsync(Guid businessId, Guid paymentId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<string>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!BillingAccess.MayView(b, caller)) return Result<string>.Fail(ErrorKind.Forbidden, "Only the owner can see invoices.");
        // The payment must belong to this business, or one shop could read another's invoices.
        var p = await payments.GetByIdAsync(paymentId, ct);
        if (p is null || p.BusinessId != b.Id || !p.IsPaid) return Result<string>.Fail(ErrorKind.NotFound, "Invoice not found.");
        return Result<string>.Ok(InvoiceRenderer.Render(p, b, seller));
    }
}

public static class InvoiceRenderer
{
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
    private static string Rs(long paise) => "Rs " + (paise / 100m).ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("en-IN"));

    public static string Render(Payment p, Business b, InvoiceSeller seller)
    {
        var tax = !string.IsNullOrWhiteSpace(seller.Gstin);
        var title = tax ? "Tax invoice" : "Payment receipt";
        var paid = p.PaidAt ?? p.CreatedAt;
        var from = paid;
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">")
          .Append("<meta name=\"robots\" content=\"noindex\"><title>").Append(E(title)).Append(' ').Append(E(p.InvoiceNumber)).Append("</title><style>")
          .Append("body{font:15px/1.5 system-ui,sans-serif;color:#14201d;max-width:720px;margin:24px auto;padding:0 16px}")
          .Append("h1{margin:0 0 4px}table{width:100%;border-collapse:collapse;margin:18px 0}")
          .Append("th,td{padding:8px 10px;border-bottom:1px solid #ddd;text-align:left}td.n,th.n{text-align:right}")
          .Append(".muted{color:#586663}.row{display:flex;justify-content:space-between;gap:24px;flex-wrap:wrap}")
          .Append("button{font:inherit;padding:8px 16px;border-radius:8px;border:1px solid #0b6b5c;background:#0b6b5c;color:#fff;cursor:pointer}")
          .Append("@media print{button{display:none}}</style></head><body>")
          .Append("<div class=\"row\"><div><h1>").Append(E(title)).Append("</h1><div class=\"muted\">Number ").Append(E(p.InvoiceNumber))
          .Append("<br>Date ").Append(paid.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)).Append("</div></div>")
          .Append("<div><strong>").Append(E(seller.Name)).Append("</strong>");
        if (!string.IsNullOrWhiteSpace(seller.Address)) sb.Append("<br>").Append(E(seller.Address));
        if (tax) sb.Append("<br>GSTIN ").Append(E(seller.Gstin));
        sb.Append("</div></div>")
          .Append("<p><strong>Billed to</strong><br>").Append(E(b.Name)).Append("<br>").Append(E(b.Area)).Append(", Belagavi</p>")
          .Append("<table><thead><tr><th>Description</th><th class=\"n\">Amount</th></tr></thead><tbody>")
          .Append("<tr><td>OnBazr website and listing, one year from ").Append(from.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture))
          .Append(" (").Append(E(b.Subdomain)).Append(")</td><td class=\"n\">").Append(Rs(p.BasePaise)).Append("</td></tr>")
          .Append("<tr><td>GST at ").Append(p.GstPercent).Append("%</td><td class=\"n\">").Append(Rs(p.GstPaise)).Append("</td></tr>")
          .Append("<tr><th>Total paid</th><th class=\"n\">").Append(Rs(p.AmountPaise)).Append("</th></tr></tbody></table>")
          .Append("<p class=\"muted\">")
          .Append(p.Provider == Payment.OfflineProvider ? "Paid to the OnBazr team and recorded by them." : "Paid online. Payment reference " + E(p.ProviderPaymentId ?? p.ProviderOrderId) + ".")
          .Append("</p>");
        if (!tax) sb.Append("<p class=\"muted\">This is a receipt for your records. It is not a GST tax invoice.</p>");
        sb.Append("<p><button onclick=\"window.print()\">Print or save as PDF</button></p></body></html>");
        return sb.ToString();
    }
}

/// <summary>
/// Emails a shop's owner as the year runs out: about 30 days, 7 days and 1 day before, and once when it has ended.
/// Each reminder is sent once per year. A failed send is tried again on the next run.
/// </summary>
public sealed class SendRenewalRemindersHandler(
    IBusinessRepository businesses, IUserRepository users, IEmailSender email, IClock clock, IUnitOfWork uow)
{
    public static int StageFor(int daysLeft) => daysLeft <= 0 ? 4 : daysLeft <= 1 ? 3 : daysLeft <= 7 ? 2 : daysLeft <= 30 ? 1 : 0;

    public async Task<int> HandleAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var sent = 0;
        foreach (var b in await businesses.ListActivePaidAsync(ct))
        {
            if (b.PaidUntil is not { } until || b.OwnerUserId is not { } ownerId) continue;
            var daysLeft = (int)Math.Ceiling((until - now).TotalDays);
            var stage = StageFor(daysLeft);
            if (stage <= b.RenewalReminderStage) continue;

            var owner = await users.GetByIdAsync(ownerId, ct);
            if (owner is not { IsActive: true } || string.IsNullOrWhiteSpace(owner.Email)) continue;
            try
            {
                await email.SendRenewalReminderAsync(owner.Email, b.Name, b.Id, daysLeft, until, ct);
                b.MarkReminderSent(stage);
                await uow.SaveChangesAsync(ct);   // saved straight away so a crash cannot cause a second email
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { /* tried again on the next run */ }
        }
        return sent;
    }
}
