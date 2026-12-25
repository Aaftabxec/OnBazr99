using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OnBazr.Application.Abstractions;
using OnBazr.Domain.Users;

namespace OnBazr.Infrastructure.Services;

public sealed class SystemClock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }

public sealed class OtpCodeGenerator : IOtpCodeGenerator
{
    public string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
}

public sealed class SecurityOptions
{
    public string OtpPepper { get; set; } = "";
    public string JwtKey { get; set; } = "";
    public string JwtIssuer { get; set; } = "onbazr";
    public string JwtAudience { get; set; } = "onbazr";
    public int JwtHours { get; set; } = 8;
}

public sealed class HmacOtpHasher(IOptions<SecurityOptions> options) : IOtpHasher
{
    public string Hash(string email, string code)
    {
        using var h = new HMACSHA256(Encoding.UTF8.GetBytes(options.Value.OtpPepper));
        return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes($"{email}:{code}")));
    }
}

public sealed class JwtTokenService(IOptions<SecurityOptions> options, IClock clock) : ITokenService
{
    public string Issue(User user)
    {
        var o = options.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(o.JwtKey));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = o.JwtIssuer,
            Audience = o.JwtAudience,
            Expires = clock.UtcNow.AddHours(o.JwtHours).UtcDateTime,
            Subject = new System.Security.Claims.ClaimsIdentity(
            [
                new("sub", user.Id.ToString()),
                new("email", user.Email),
                new("role", user.Role.ToString()),
                new("pv", OnBazr.Application.Auth.PasswordStamp.Of(user.PasswordHash))
            ]),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}

/// <summary>Used until an email provider is configured. Never logs the code.</summary>
public sealed class NotConfiguredEmailSender(ILogger<NotConfiguredEmailSender> log) : IEmailSender
{
    public Task SendOtpAsync(string email, string code, CancellationToken ct)
    {
        log.LogError("No email provider is configured, so a sign-in code could not be sent.");
        throw new InvalidOperationException("Email delivery is not configured.");
    }

    public Task SendTeamInviteAsync(string email, string name, string shopName, CancellationToken ct)
        => throw new InvalidOperationException("Email delivery is not configured.");

    public Task SendStaffInviteAsync(string email, string name, string role, CancellationToken ct)
        => throw new InvalidOperationException("Email delivery is not configured.");

    public Task SendNewOrderAsync(string email, string shopName, Guid businessId, OrderAlert order, CancellationToken ct)
        => throw new InvalidOperationException("Email delivery is not configured.");

    public Task SendRenewalReminderAsync(string email, string shopName, Guid businessId, int daysLeft, DateTimeOffset paidUntil, CancellationToken ct)
        => throw new InvalidOperationException("Email delivery is not configured.");

    public Task SendPaymentWaitingAsync(string email, string shopName, Guid businessId, CancellationToken ct)
        => throw new InvalidOperationException("Email delivery is not configured.");

    public Task SendNoticeAsync(string email, string subject, string message, CancellationToken ct)
        => throw new InvalidOperationException("Email delivery is not configured.");
}

/// <summary>
/// Sends order alerts on a background task so the customer's request returns at once. Failures are logged and dropped:
/// the order is already saved and also shows in the shop's Orders tab.
/// </summary>
public sealed class BackgroundOrderAlerts(IEmailSender email, ILogger<BackgroundOrderAlerts> log) : IOrderAlerts
{
    public void Send(IReadOnlyList<string> emails, string shopName, Guid businessId, OrderAlert order)
    {
        if (emails.Count == 0) return;
        _ = Task.Run(async () =>
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            foreach (var to in emails)
            {
                try { await email.SendNewOrderAsync(to, shopName, businessId, order, timeout.Token); }
                catch (Exception ex) { log.LogWarning(ex, "Could not send an order alert for order {Reference}.", order.Reference); }
            }
        });
    }
}

/// <summary>Development sender: writes the code to the log. Replace with a real provider before launch.</summary>
public sealed class LogEmailSender(ILogger<LogEmailSender> log) : IEmailSender
{
    public bool DeliversMail => false;

    public Task SendOtpAsync(string email, string code, CancellationToken ct)
    {
        log.LogWarning("DEV EMAIL to {Email}: sign-in code {Code}", email, code);
        return Task.CompletedTask;
    }

    public Task SendTeamInviteAsync(string email, string name, string shopName, CancellationToken ct)
    {
        log.LogWarning("DEV EMAIL to {Email}: {Name} was added to {Shop}", email, name, shopName);
        return Task.CompletedTask;
    }

    public Task SendStaffInviteAsync(string email, string name, string role, CancellationToken ct)
    {
        log.LogWarning("DEV EMAIL to {Email}: {Name} was added as {Role}", email, name, role);
        return Task.CompletedTask;
    }

    public Task SendNewOrderAsync(string email, string shopName, Guid businessId, OrderAlert order, CancellationToken ct)
    {
        log.LogWarning("DEV EMAIL to {Email}: new order {Reference} for {Shop} ({Count} items)", email, order.Reference, shopName, order.Lines.Count);
        return Task.CompletedTask;
    }

    public Task SendRenewalReminderAsync(string email, string shopName, Guid businessId, int daysLeft, DateTimeOffset paidUntil, CancellationToken ct)
    {
        log.LogWarning("DEV EMAIL to {Email}: renewal reminder for {Shop}, {Days} days left", email, shopName, daysLeft);
        return Task.CompletedTask;
    }

    public Task SendPaymentWaitingAsync(string email, string shopName, Guid businessId, CancellationToken ct)
    {
        log.LogWarning("DEV EMAIL to {Email}: {Shop} is waiting for payment to go live", email, shopName);
        return Task.CompletedTask;
    }

    public Task SendNoticeAsync(string email, string subject, string message, CancellationToken ct)
    {
        log.LogWarning("DEV EMAIL to {Email}: staff message '{Subject}'", email, subject);
        return Task.CompletedTask;
    }
}

public sealed class PlatformOptions { public string PublicUrl { get; set; } = ""; }

public sealed class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";
    /// <summary>The name people see in their inbox next to the address.</summary>
    public string FromName { get; set; } = "OnBazr";
    /// <summary>Where replies go (for example a support address). Empty means replies go to From.</summary>
    public string ReplyTo { get; set; } = "";
}

/// <summary>Turns the plain-text emails into a clean, branded HTML message. The plain text is still sent alongside it.</summary>
internal static class EmailLayout
{
    private static readonly System.Text.RegularExpressions.Regex Link = new(@"https?://[^\s<>""]+", System.Text.RegularExpressions.RegexOptions.Compiled);

    public static string Html(string subject, string plainBody)
    {
        static string Enc(string s) => System.Net.WebUtility.HtmlEncode(s);
        var paragraphs = plainBody.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(p =>
            {
                var html = Link.Replace(Enc(p.Trim()), m => $"<a href=\"{m.Value}\" style=\"color:#0b6b5c;\">{m.Value}</a>");
                return $"<p style=\"margin:0 0 16px;line-height:1.55;\">{html.Replace("\n", "<br>")}</p>";
            });
        return
            "<!doctype html><html><body style=\"margin:0;padding:0;background:#f7f6f2;\">" +
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f7f6f2;padding:24px 12px;\"><tr><td align=\"center\">" +
            "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:560px;background:#ffffff;border:1px solid #e3e5df;border-radius:12px;overflow:hidden;font-family:Segoe UI,Roboto,Arial,sans-serif;color:#14201d;font-size:15px;\">" +
            "<tr><td style=\"background:#0b6b5c;padding:18px 24px;color:#ffffff;font-size:20px;font-weight:700;\">OnBazr</td></tr>" +
            $"<tr><td style=\"padding:24px 24px 8px;\"><h1 style=\"margin:0 0 16px;font-size:18px;line-height:1.3;\">{Enc(subject)}</h1>{string.Concat(paragraphs)}</td></tr>" +
            "<tr><td style=\"padding:16px 24px 22px;border-top:1px solid #e3e5df;color:#586663;font-size:12px;line-height:1.5;\">" +
            "OnBazr &middot; India&rsquo;s Marketplace, Just Around You.<br>This is an automatic message from OnBazr. If you did not expect it, you can ignore it.</td></tr>" +
            "</table></td></tr></table></body></html>";
    }
}

/// <summary>Sends the sign-in code over SMTP (for example Gmail with an app password). The code is never logged.</summary>
public sealed class SmtpEmailSender(
    Microsoft.Extensions.Options.IOptions<SmtpOptions> options,
    Microsoft.Extensions.Options.IOptions<PlatformOptions> platform,
    ILogger<SmtpEmailSender> log) : IEmailSender
{
    public Task SendOtpAsync(string email, string code, CancellationToken ct) => SendAsync(email,
        "Your OnBazr sign-in code",
        $"Your OnBazr sign-in code is {code}.\nIt expires in 10 minutes.\nIf you did not ask for this code, you can ignore this email.", ct);

    public Task SendTeamInviteAsync(string email, string name, string shopName, CancellationToken ct)
    {
        var url = platform.Value.PublicUrl.TrimEnd('/');
        var safeShop = new string(shopName.Where(c => !char.IsControl(c)).ToArray());
        var link = string.IsNullOrWhiteSpace(url) ? "the OnBazr website" : $"{url}/login";
        return SendAsync(email, $"You now have access to {safeShop} on OnBazr",
            $"Hello {name},\n\n{safeShop} has added you as a login on OnBazr, so you can help manage the shop's listing and website.\n\n" +
            $"To sign in, go to {link}, enter this email address, and we will send you a one-time code.\n\n" +
            "If you were not expecting this, you can ignore this email.", ct);
    }

    public Task SendStaffInviteAsync(string email, string name, string role, CancellationToken ct)
    {
        var url = platform.Value.PublicUrl.TrimEnd('/');
        var link = string.IsNullOrWhiteSpace(url) ? "the OnBazr website" : $"{url}/login";
        return SendAsync(email, "You have been added to the OnBazr team",
            $"Hello {name},\n\nYou have been added to the OnBazr team as {role}.\n\n" +
            $"To sign in, go to {link}, enter this email address, and we will send you a one-time code.\n\n" +
            "If you were not expecting this, you can ignore this email.", ct);
    }

    public Task SendNewOrderAsync(string email, string shopName, Guid businessId, OrderAlert order, CancellationToken ct)
    {
        var url = platform.Value.PublicUrl.TrimEnd('/');
        // Headers cannot hold line breaks, and the shop name is typed by a person.
        static string OneLine(string s, int max) => new string(s.Where(c => !char.IsControl(c)).ToArray()) is var t && t.Length > max ? t[..max] : t;
        var safeShop = OneLine(shopName, 80);
        var total = order.TotalPaise is { } p ? $"\nTotal about Rs {p / 100m:N0} (the shop confirms the final price)" : "";
        var where = string.IsNullOrWhiteSpace(url) ? "your OnBazr dashboard" : $"{url}/manage/{businessId}";
        var body =
            $"You have a new order on your OnBazr website ({safeShop}).\n\n" +
            $"Order {order.Reference}\n" +
            $"Customer: {OneLine(order.CustomerName, 80)}\nPhone: {OneLine(order.Phone, 20)}\n" +
            (string.IsNullOrWhiteSpace(order.Address) ? "" : $"Address: {order.Address}\n") +
            (string.IsNullOrWhiteSpace(order.Note) ? "" : $"Note: {order.Note}\n") +
            "\nItems:\n" + string.Join("\n", order.Lines.Select(l => "  " + l)) + total + "\n\n" +
            "Please call the customer to confirm. They will pay you directly, at the shop or on delivery.\n\n" +
            $"Confirm or cancel the order here (open the Orders tab): {where}";
        return SendAsync(email, $"New order {order.Reference} for {safeShop}", body, ct);
    }

    public Task SendRenewalReminderAsync(string email, string shopName, Guid businessId, int daysLeft, DateTimeOffset paidUntil, CancellationToken ct)
    {
        var url = platform.Value.PublicUrl.TrimEnd('/');
        var safeShop = new string(shopName.Where(c => !char.IsControl(c)).ToArray());
        var where = string.IsNullOrWhiteSpace(url) ? "your OnBazr dashboard" : $"{url}/admin";
        var date = paidUntil.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var (subject, lead) = daysLeft switch
        {
            <= 0 => ($"{safeShop}: your OnBazr year has ended",
                $"The year for {safeShop} on OnBazr ended on {date}. Your website and listing are no longer shown to shoppers."),
            1 => ($"{safeShop}: your OnBazr year ends tomorrow",
                $"The year for {safeShop} on OnBazr ends tomorrow ({date})."),
            _ => ($"{safeShop}: your OnBazr year ends in {daysLeft} days",
                $"The year for {safeShop} on OnBazr ends on {date}, in {daysLeft} days."),
        };
        var action = daysLeft <= 0
            ? "To put your website and listing back online, renew for another year. Your products and settings are kept."
            : "To keep your website and listing online without a break, renew before then. The new year is added after your current one ends, so nothing is lost by renewing early.";
        return SendAsync(email, subject,
            $"Hello,\n\n{lead}\n\n{action}\n\nRenew here: sign in at {where} and press the Renew button next to your shop, or pay the OnBazr team directly.\n\n" +
            "If you have already renewed, you can ignore this email.", ct);
    }

    public Task SendPaymentWaitingAsync(string email, string shopName, Guid businessId, CancellationToken ct)
    {
        var url = platform.Value.PublicUrl.TrimEnd('/');
        var safeShop = new string(shopName.Where(c => !char.IsControl(c)).ToArray());
        if (safeShop.Length > 80) safeShop = safeShop[..80];
        var where = string.IsNullOrWhiteSpace(url) ? "your OnBazr dashboard" : $"{url}/admin";
        return SendAsync(email, $"{safeShop}: waiting for your payment to go live on OnBazr",
            $"Hello,\n\nYour request to list {safeShop} on OnBazr has been approved. It is now waiting for your payment to go live.\n\n" +
            "The yearly fee is Rs 5,000 plus 18% GST (Rs 5,900 in all). Once it is paid, your website and listing go live on OnBazr for one year.\n\n" +
            $"To pay: sign in at {where} and press the Pay button next to your shop, or pay the OnBazr team directly.\n\n" +
            "If you have already paid, you can ignore this email.", ct);
    }

    public Task SendNoticeAsync(string email, string subject, string message, CancellationToken ct) =>
        SendAsync(email, subject, message, ct);

    private async Task SendAsync(string email, string subject, string body, CancellationToken ct)
    {
        var o = options.Value;
        var fromName = string.IsNullOrWhiteSpace(o.FromName) ? "OnBazr" : new string(o.FromName.Where(c => !char.IsControl(c)).ToArray());

        // MailKit speaks SMTP correctly with Gmail and others (the older built-in client was closing the connection).
        var message = new MimeKit.MimeMessage();
        message.From.Add(new MimeKit.MailboxAddress(fromName, string.IsNullOrWhiteSpace(o.From) ? o.User : o.From));
        message.To.Add(MimeKit.MailboxAddress.Parse(email));
        if (!string.IsNullOrWhiteSpace(o.ReplyTo) && MimeKit.MailboxAddress.TryParse(o.ReplyTo.Trim(), out var reply))
            message.ReplyTo.Add(reply);
        message.Subject = new string(subject.Where(c => !char.IsControl(c)).ToArray());
        message.Body = new MimeKit.BodyBuilder { TextBody = body, HtmlBody = EmailLayout.Html(subject, body) }.ToMessageBody();

        using var client = new MailKit.Net.Smtp.SmtpClient { Timeout = 30_000 };
        try
        {
            // 587 starts plain and upgrades with STARTTLS; 465 is encrypted from the first byte.
            await client.ConnectAsync(o.Host, o.Port,
                o.Port == 465 ? MailKit.Security.SecureSocketOptions.SslOnConnect : MailKit.Security.SecureSocketOptions.StartTls, ct);
            await client.AuthenticateAsync(o.User, o.Password, ct);
            await client.SendAsync(message, ct);
            await client.DisconnectAsync(true, ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Sending an email failed.");
            throw;
        }
    }
}
