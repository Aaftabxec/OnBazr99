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
}

public sealed class PlatformOptions { public string PublicUrl { get; set; } = ""; }

public sealed class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string User { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "";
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
        var total = order.TotalPaise is { } p ? $"\nTotal about ₹{p / 100m:N0} (the shop confirms the final price)" : "";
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

    private async Task SendAsync(string email, string subject, string body, CancellationToken ct)
    {
        var o = options.Value;
        using var client = new System.Net.Mail.SmtpClient(o.Host, o.Port)
        {
            EnableSsl = true,
            Credentials = new System.Net.NetworkCredential(o.User, o.Password),
        };
        using var message = new System.Net.Mail.MailMessage(
            new System.Net.Mail.MailAddress(string.IsNullOrWhiteSpace(o.From) ? o.User : o.From, "OnBazr"),
            new System.Net.Mail.MailAddress(email))
        {
            Subject = subject,
            Body = body,
        };
        try { await client.SendMailAsync(message, ct); }
        catch (Exception ex)
        {
            log.LogError(ex, "Sending an email failed.");
            throw;
        }
    }
}
