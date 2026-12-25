using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

public enum SiteSource { Template = 0, Upload = 1, External = 2 }
public enum HostingMode { Hosted = 0, ListingOnly = 1 }
public enum BusinessStatus { Pending = 0, Active = 1, Suspended = 2 }

public class Business : Entity
{
    public const int MaxKeywords = 30;
    /// <summary>Most logins per shop, counting the owner.</summary>
    public const int MaxLogins = 5;

    private Business() { }

    public string Name { get; private set; } = "";
    public string Subdomain { get; private set; } = "";
    public Guid CategoryId { get; private set; }
    public string Area { get; private set; } = "";
    public string Tagline { get; private set; } = "";
    public List<string> Keywords { get; private set; } = [];
    public List<string> PaymentOptions { get; private set; } = [];
    public decimal? PriceFrom { get; private set; }
    public decimal? PriceTo { get; private set; }
    public SiteSource SiteSource { get; private set; }
    public HostingMode HostingMode { get; private set; }
    /// <summary>The shop's own domain (hosted by us) or its external site URL (listing only).</summary>
    public string? CustomDomain { get; private set; }
    public string? ExternalUrl { get; private set; }
    /// <summary>Template id and form content (JSON) when the site is generated from a template.</summary>
    public string? TemplateId { get; private set; }
    public string? SiteContentJson { get; private set; }
    public DateTimeOffset? SiteUpdatedAt { get; private set; }
    public BusinessStatus Status { get; private set; } = BusinessStatus.Pending;
    public Guid? OwnerUserId { get; private set; }
    public DateTimeOffset? PaidUntil { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>Extra logins for the shop besides the owner.</summary>
    public List<BusinessMember> Members { get; private set; } = [];

    public static Business Register(
        string name, string subdomain, Guid categoryId, string area, string tagline,
        IEnumerable<string> keywords, SiteSource siteSource, HostingMode hostingMode,
        string? externalUrl, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Business name is required.");
        if (string.IsNullOrWhiteSpace(area)) throw new DomainException("Area is required.");

        var b = new Business
        {
            Name = name.Trim(),
            Subdomain = Businesses.Subdomain.Validate(subdomain),
            CategoryId = categoryId,
            Area = area.Trim(),
            Tagline = (tagline ?? "").Trim(),
            SiteSource = siteSource,
            HostingMode = hostingMode,
            CreatedAt = now
        };
        b.SetKeywords(keywords);

        if (hostingMode == HostingMode.ListingOnly)
        {
            b.ExternalUrl = NormalizeUrl(externalUrl);
            b.SiteSource = SiteSource.External;
        }
        return b;
    }

    public void UpdateListing(string area, string tagline)
    {
        if (string.IsNullOrWhiteSpace(area)) throw new DomainException("Area is required.");
        if (area.Trim().Length > 120) throw new DomainException("Area can be at most 120 characters.");
        if ((tagline ?? "").Trim().Length > 200) throw new DomainException("Tagline can be at most 200 characters.");
        Area = area.Trim();
        Tagline = (tagline ?? "").Trim();
    }

    public void SetKeywords(IEnumerable<string> keywords)
    {
        var cleaned = (keywords ?? [])
            .Select(k => k.Trim().ToLowerInvariant())
            .Where(k => k.Length is >= 2 and <= 40)
            .Distinct()
            .ToList();
        if (cleaned.Count > MaxKeywords)
            throw new DomainException($"At most {MaxKeywords} keywords are allowed.");
        Keywords = cleaned;
    }

    public void SetPaymentOptions(IEnumerable<string> options) =>
        PaymentOptions = (options ?? []).Select(o => o.Trim()).Where(o => o.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public void SetPriceRange(decimal? from, decimal? to)
    {
        if (from < 0 || to < 0 || (from is not null && to is not null && from > to))
            throw new DomainException("Price range is invalid.");
        PriceFrom = from;
        PriceTo = to;
    }

    public void SetCustomDomain(string? domain)
    {
        if (HostingMode != HostingMode.Hosted)
            throw new DomainException("Custom domains apply only to sites hosted by us.");
        CustomDomain = string.IsNullOrWhiteSpace(domain) ? null : domain.Trim().ToLowerInvariant();
    }

    public void AssignOwner(Guid userId) => OwnerUserId = userId;

    public void ApplyTemplate(string templateId, string contentJson, DateTimeOffset now)
    {
        if (HostingMode != HostingMode.Hosted)
            throw new DomainException("Listing-only businesses do not have a site hosted by us.");
        if (string.IsNullOrWhiteSpace(templateId)) throw new DomainException("A template is required.");
        TemplateId = templateId;
        SiteContentJson = contentJson;
        SiteSource = SiteSource.Template;
        SiteUpdatedAt = now;
    }

    public void MarkSiteUploaded(DateTimeOffset now)
    {
        if (HostingMode != HostingMode.Hosted)
            throw new DomainException("Listing-only businesses do not have a site hosted by us.");
        SiteSource = SiteSource.Upload;
        SiteUpdatedAt = now;
    }

    public bool CanBeManagedBy(Guid userId, bool isStaff) =>
        isStaff || OwnerUserId == userId || Members.Any(m => m.UserId == userId);

    /// <summary>Only OnBazr staff and the shop's owner can add or remove team logins.</summary>
    public bool CanManageTeam(Guid userId, bool isStaff) => isStaff || OwnerUserId == userId;

    public void AddMember(Guid userId, DateTimeOffset now)
    {
        if (OwnerUserId == userId) throw new DomainException("That person is already the owner of this shop.");
        if (Members.Any(m => m.UserId == userId)) throw new DomainException("That person already has a login for this shop.");
        if (LoginCount >= MaxLogins) throw new DomainException($"A shop can have at most {MaxLogins} logins, including the owner.");
        Members.Add(new BusinessMember(Id, userId, now));
    }

    public int LoginCount => Members.Count + (OwnerUserId is null ? 0 : 1);

    public bool RemoveMember(Guid userId) => Members.RemoveAll(m => m.UserId == userId) > 0;

    /// <summary>Records an annual payment (Rs 5,000 + GST per year) and activates the listing.</summary>
    public void RecordAnnualPayment(DateTimeOffset now)
    {
        var start = PaidUntil is { } p && p > now ? p : now;
        PaidUntil = start.AddYears(1);
        Status = BusinessStatus.Active;
        RenewalReminderStage = 0;   // a new year starts with no reminders sent
    }

    /// <summary>
    /// How far through the renewal reminders this shop is: 0 none, 1 about 30 days left, 2 about 7 days, 3 about 1 day,
    /// 4 the year has ended. It only ever moves forward until the next payment, so no reminder is sent twice.
    /// </summary>
    public int RenewalReminderStage { get; private set; }

    public void MarkReminderSent(int stage)
    {
        if (stage is < 1 or > 4) throw new DomainException("Unknown reminder.");
        if (stage > RenewalReminderStage) RenewalReminderStage = stage;
    }

    /// <summary>Renewal opens this many days before the due date, so a shop can never be paid more than a year or so ahead.</summary>
    public const int RenewalWindowDays = 30;

    public DateTimeOffset? RenewalOpensAt => PaidUntil?.AddDays(-RenewalWindowDays);

    public bool CanTakePayment(DateTimeOffset now) => RenewalOpensAt is not { } opens || now >= opens;

    public void Suspend() => Status = BusinessStatus.Suspended;

    public bool IsLive(DateTimeOffset now) => Status == BusinessStatus.Active && PaidUntil is { } p && p > now;

    private static string NormalizeUrl(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new DomainException("A valid http or https URL is required for listing-only businesses.");
        return uri.ToString();
    }
}
