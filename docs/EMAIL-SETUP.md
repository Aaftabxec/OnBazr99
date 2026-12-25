# OnBazr email setup

OnBazr sends these emails to the addresses on file for a business (the owner's login email) and to staff:

| Email | When |
|---|---|
| Payment reminder ("waiting for payment to go live") | Staff press **Email reminder** on a shop that is not live |
| Renewal reminders | Automatically: 30 days, 7 days and 1 day before the year ends, and once when it has ended |
| New order alert | A customer places an order on a shop's website |
| Sign-in code, team and staff invites | Sign-in, adding a login |

Until an email account is connected, the app only **writes these emails to the server log** and says "Email not delivered". Nothing reaches an inbox.

## 1. Create the sender account

The account has to be created by you, because the provider asks for your phone number, a CAPTCHA and a password.

| Option | Cost | Good for |
|---|---|---|
| **Brevo** (brevo.com), SMTP relay | Free: 300 emails a day | The best free start. Verify one sender address (or your domain). |
| **Zoho Mail** or **Google Workspace** | Paid, per mailbox | A real business address such as `hello@onbazr.in` that also receives replies. |
| **Gmail** (free account) | Free, about 500 a day | A quick start only. Mail may land in spam more often. |

A business domain (for example `onbazr.in`) with its own mailbox looks the most professional and reaches inboxes most reliably.

### Gmail: App password
1. Turn on 2-Step Verification for the account.
2. Open myaccount.google.com/apppasswords and create an app password named "OnBazr". Copy the 16 characters.
3. Use the Gmail address as `User` and `From`, and the app password as `Password`. Never use the normal password.

### Brevo
1. Sign up, then SMTP & API, then SMTP. Note the **server** (`smtp-relay.brevo.com`), **port** 587, **login** and generate an **SMTP key** (this is the password).
2. Under Senders, add and verify the address you will send from.

## 2. Connect it to OnBazr

Set these four to six values. On this computer put them in `src/OnBazr.Api/appsettings.Development.json`, which is git-ignored so a password in it cannot be pushed to GitHub:

```json
"Email": {
  "Smtp": {
    "Host": "smtp.gmail.com",
    "Port": 587,
    "User": "you@example.com",
    "Password": "the-app-password-or-smtp-key",
    "From": "you@example.com",
    "FromName": "OnBazr",
    "ReplyTo": "support@example.com"
  }
}
```

On a hosted server use environment settings instead (never commit them):

```
Email__Smtp__Host
Email__Smtp__Port
Email__Smtp__User
Email__Smtp__Password
Email__Smtp__From
Email__Smtp__FromName   (optional, default OnBazr)
Email__Smtp__ReplyTo    (optional)
```

Port 587 with STARTTLS is used. Also set `Platform__PublicUrl` to the public website address, so the links inside emails point to the right place.

## 3. Check it works

Restart the API, sign in as an admin, open **Dashboard, then Businesses** and press **Email reminder** on a shop that is waiting for payment. A pop-up says "Email sent" with the owner's name and address, or "Email not delivered" if no account is connected, or shows the mail server's own reason if sending fails (for example, wrong password).

## 4. Make sure mail reaches the inbox (business domain only)

If you send from your own domain, add the DNS records your mail provider shows you:

- **SPF**: a TXT record that lists the provider as allowed to send for your domain.
- **DKIM**: a TXT/CNAME record the provider gives you, which signs each email.
- **DMARC**: a TXT record at `_dmarc.your-domain`, for example `v=DMARC1; p=none; rua=mailto:you@your-domain`. Start with `p=none`, tighten later.

Without these, Gmail and others often send the mail to spam.

## Notes
- The emails are sent as clean branded HTML with a plain-text copy.
- A failed send is reported to staff with the reason; a payment reminder that failed does not block a retry.
- The same shop cannot be sent a payment reminder twice within 10 minutes.
- Keep passwords out of git: `appsettings.Development.json` is ignored. Do not paste them into chat or issues.
