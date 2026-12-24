# OnBazr

Directory of local businesses in Belagavi plus managed static websites for each business.
Project brief: `../Planning/OnBazr-project-brief.txt`.

## Structure (clean architecture)

```
src/OnBazr.Domain          entities and rules, no dependencies
src/OnBazr.Application     use cases and ports (interfaces), depends on Domain only
src/OnBazr.Infrastructure  EF Core SQL Server, JWT, email, repositories
src/OnBazr.Api             ASP.NET Core minimal API, composition root
tests/                     Domain and Application unit tests
web/                       React + TypeScript (Vite) frontend
```

Runtime: .NET 10 (LTS), pinned in `global.json`. Plan to move to the next LTS when it ships.

## Run locally

1. SQL Server: `docker run -d --name onbazr-sql -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=Dev_Passw0rd!2026" -p 1433:1433 mcr.microsoft.com/mssql/server:2022-latest`
2. API: `cd src/OnBazr.Api; dotnet run` (Development applies migrations, seeds the 5 categories and the dev admin `admin@onbazr.test`).
3. Web: `cd web; npm install; npm run dev` (proxies `/api` to the API).
4. Sign in with the admin email. In Development the one-time code is written to the API log (`DEV EMAIL ...`).

## Test

`dotnet test` for backend unit tests. `npm run lint` and `npm run build` in `web/`.

## Configuration

Secrets are not in the repo. `Security:JwtKey` and `Security:OtpPepper` must be set per environment
(Azure app settings or Key Vault). Development values live in `appsettings.Development.json` and are not for production.

## Status

Full list with requirement IDs: `docs/PRD.md`. Working rules: `docs/PROJECT-RULES.md`.

Done: OTP email sign-in by SMTP, roles (Admin, Manager, Owner), business registration, annual payment recording,
keyword search with filters, 25 templates (5 per category) with a simple form, safe static zip upload,
site hosting by subdomain, custom domain lookup and path URLs (`/sites/<shop>/`), owner and staff dashboards,
Manage website page, staff management, product photo upload, up to 5 logins per shop with invite emails, `robots.txt`, sitemaps and noindex on private pages,
secrets from Azure Key Vault, deployment to Azure App Service on a temporary SQLite database.

Not done: permanent database and backups, domain, custom-domain HTTPS certificates,
GST and invoices, serving uploaded sites from a separate registrable domain,
Google and Bing submission, Website Builder, e-commerce, delivery.

## Sign-in email (SMTP)

Without `Email:Smtp:Host`, Development only writes the sign-in code to the API log and Production refuses to send.
To send real email, set these (user-secrets locally, app settings or Key Vault in Azure; never commit them):
`Email:Smtp:Host` (`smtp.gmail.com`), `Email:Smtp:Port` (`587`), `Email:Smtp:User` (the Gmail address),
`Email:Smtp:Password` (a Gmail app password; needs 2-step verification), optional `Email:Smtp:From`.
A code is only sent to an email that already exists as a user; unknown emails get no message by design.

## Staff users

Admins add, change and switch off staff (Admin and Manager) from Dashboard, then Manage staff. A change takes effect at once,
because every signed-in request rechecks the account. The scripts `deploy/add-staff-user.sql` (SQL Server) and
`deploy/add-staff-user.sqlite.sql` (SQLite) remain for recovery, for example if no admin can sign in.

## Site hosting notes

- Uploads accept static files only (whitelisted extensions), are size limited and never executed.
- A shop's site is public only while its annual payment is current.
- `Platform:SiteUrlMode` is `Subdomain` (needs wildcard DNS) or `Path` (works on any host, for example the default Azure URL).
- Site files live under `Sites:Root` (default `sites-data`). On Azure App Service use a path under `/home` so files persist.
