# OnBazr: Project Requirements Document

Version 1.1, dated 24 December 2026. Status describes the `Dev` branch on that date. Version 1.1 records the move from code sign-in to passwords, public sign-up and the request flow, product categories, orders, online payment of the yearly fee, invoices, renewal reminders and the legal pages.

## 1. Purpose

OnBazr is a managed website platform for local businesses with a searchable directory on top. A shopper searches the directory, finds a business and visits that business's own website.

Shops get hosting and a web presence without handling the technical work. Shoppers can place orders on a shop's website; they pay the shop directly, and OnBazr does not handle that money. Delivery is planned for later.

## 2. Users

| User | Who | What they can do |
| --- | --- | --- |
| Shopper | Member of the public | Search and filter the directory, visit shop sites. No sign-in. |
| Admin, Manager | OnBazr team | Add businesses, record payments, manage any shop. |
| Owner | The shop | Manage their own shop's listing, website and team logins. |
| Team member | Shop's staff | Manage the listing and website of the shop. Cannot change the team. |

Only the OnBazr team can add a business.

## 3. Market and launch

* First city: Belagavi (Belgaum), Karnataka. Other cities later.
* First customers: established local retail shops with many products.
* Version 1 target: 31 December 2026. Public launch: 15 January 2027.

## 4. Pricing

* Static website: Rs 5,000 plus GST per year. Renewal is the same price plus GST.
* Dynamic services are priced later.
* The fee is collected by the OnBazr team outside the system. Staff record the payment, which keeps the shop live for one year.

## 5. Functional requirements

Status key: **Done**, **Partial**, **Pending**, **Parked**.

### 5.1 Sign in

| ID | Requirement | Status |
| --- | --- | --- |
| A1 | Sign-in with email and password. Passwords are stored as PBKDF2 hashes. (Replaces the earlier 6 digit email code.) | Done |
| A2 | Five wrong passwords lock the account for 15 minutes. An admin can reset a password. | Done |
| A3 | A session lasts 8 hours. It ends at once if the account is switched off, its role changes or its password is changed. | Done |
| A4 | Anyone can sign up for an owner account. Sign-ups are limited to 30 an hour for the whole site, and cannot take over an existing account. | Done |

### 5.2 Businesses and payments

| ID | Requirement | Status |
| --- | --- | --- |
| B1 | Staff register a business with name, web address, category, area, tagline, keywords, payment options, price range and owner. | Done |
| B2 | Web addresses are unique and reserved words are refused. | Done |
| B3 | Staff record the annual payment. The site and listing are public only while it is current. | Done |
| B4 | GST calculation (Rs 5,000 + 18% = Rs 5,900), a payment record and printable invoice for every payment, and renewal reminder emails about 30 days, 7 days and 1 day before the year ends and once when it has ended. The invoice is a "Payment receipt" until a GST number is set in the `Invoice` settings, then a "Tax invoice". | Done |
| B6 | An owner submits a request to list a business. Staff approve or reject it. An approved shop is Pending until the yearly fee is paid. | Done |
| B7 | The owner pays the yearly fee online (Razorpay) and the shop goes live. A signed webhook also makes it live if the owner closes the page. Needs live Razorpay keys, not yet tested with real money. | Done (needs keys) |
| B5 | Admins add, change and switch off staff users in the app. Nobody can demote or switch off their own account. | Done |

### 5.3 Directory and search

| ID | Requirement | Status |
| --- | --- | --- |
| D1 | Keyword search across live businesses. | Done |
| D2 | Filters for category, area, payment option and maximum price. | Done |
| D3 | Up to 30 keywords per shop, editable after registration. | Done |
| D4 | Final content of a listing card (logo, hours and similar). | Pending decision |

### 5.4 Shop websites

A shop has one of these:

| ID | Requirement | Status |
| --- | --- | --- |
| W1 | Template: 5 categories with 5 templates each, filled through a simple form, up to 300 products in up to 30 categories (headings and jump links on the page), with up to 400 product photos. A shop can turn on Add to cart and Buy now. Orders are saved without any online payment, the shop's owner and team are emailed, and the order list is in the Orders tab. Prices are always taken from the shop's saved list. Owners see a drawing of each template and can preview it with their own details at computer or phone size. | Done |
| W2 | Owners upload product photos (JPG, PNG or WebP) in the template form, or give an image link. Photos are shrunk in the browser before upload. | Done |
| W3 | Upload a static website as a zip (up to 25 MB, 10 MB per file, 40 MB unpacked, 2000 files). | Done |
| W4 | Listing only: the directory links to the shop's existing website. | Done |
| W5 | Website Builder. | Parked |

Categories: Perfume and fragrance; Religious and gifts; Fashion and clothing; Food and restaurants; Services.

Addresses:

| ID | Requirement | Status |
| --- | --- | --- |
| H1 | Path address, `/sites/<shop>/`. Works without a domain. | Done |
| H2 | Subdomain address, `<shop>.<domain>`. Needs a domain and wildcard DNS. | Partial |
| H3 | A shop's own domain, hosted by OnBazr, with automatic HTTPS. Lookup is built, certificates are not. | Partial |

### 5.5 Manage website

| ID | Requirement | Status |
| --- | --- | --- |
| M1 | Owners edit area, tagline, keywords, payment options and price range. | Done |
| M2 | Owners apply a template or upload a site. | Done |
| M3 | Shop name, web address, category and payment status stay with the OnBazr team. | Done |

### 5.6 Team logins

| ID | Requirement | Status |
| --- | --- | --- |
| T1 | At most 5 logins per shop, including the owner. | Done |
| T2 | The owner and OnBazr staff add and remove logins. The owner cannot be removed. | Done |
| T3 | A new team member receives an email with the sign-in link. | Done |
| T4 | A daily limit on invite emails per shop. | Pending decision |

### 5.7 SEO

| ID | Requirement | Status |
| --- | --- | --- |
| S1 | `robots.txt` and sitemaps for the directory and shop sites. | Done |
| S2 | Private pages and the API are marked `noindex`. | Done |
| S3 | Canonical address and structured data on the directory home page, including up to 50 live listings. | Done |
| S4 | Submit the directory and each shop to Google and Bing, near go-live. | Pending |

## 6. Non-functional requirements

* **Security:** shops upload static files only, which are never executed. Zip uploads are checked for file type, size and unsafe paths. All text typed into templates is HTML encoded.
* **Secrets:** kept in Azure Key Vault. None in the repository.
* **Portability:** file storage and email sit behind interfaces, so hosting can move from Azure to a VPS.
* **Health check:** `/health` makes no database call.
* **Testing:** business rules are covered by automated tests.

Recommended before launch: serve uploaded shop sites from a separate domain from the dashboard.

## 7. Technology

* API: ASP.NET Core on .NET 10, clean architecture (Domain, Application, Infrastructure, Api).
* Web: React and TypeScript with Vite.
* Database: SQL Server for development. SQLite on Azure is a temporary choice.
* Hosting: Azure App Service (free plan) for now.
* Email: SMTP through a Gmail account for now.

## 8. Before public launch

1. A permanent database in place of SQLite.
2. A sender address on an OnBazr domain, and a new mail password.
3. Domain registration, trademark check, then subdomains and certificates.
4. A hosting plan without the free plan's daily limits.
5. Database backups.
6. Review of the startup step that publishes the shops in the `sites` folder. Done in part: it no longer renews expired seeded shops on restart. It still re-publishes the seeded shops' content at every start, which would overwrite an owner's edits to a seeded shop.
7. Shop owner confirmation of the details on seeded shop sites.
8. Privacy policy and terms of service. Drafted and linked in the footer (`/privacy`, `/terms`). A lawyer should review them and the contact details should be added once decided.
9. Google and Bing submission.

## 9. Parked

* **Collecting shoppers' money for shops.** Orders are placed without online payment. Collecting and paying out other businesses' money may fall under RBI payment aggregator rules. Take advice from a chartered accountant or lawyer before building. (OnBazr's own yearly fee is collected online, which is a different matter.)
* **Delivery.**
* **Website Builder.**

## 10. Open decisions

* What a listing card shows.
* Daily limit on invite emails.
* Final domain and contact details.
