using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

public enum RequestStatus { Submitted = 0, Approved = 1, Rejected = 2 }

/// <summary>
/// A signed-in person asking OnBazr to list their business. Staff approve or reject it. Approving creates the business
/// (awaiting payment) with the requester as owner; it goes live once staff record the annual payment.
/// </summary>
public class BusinessRequest : Entity
{
    public const int MaxOpenPerUser = 3;
    public const int MaxMessage = 500;

    private BusinessRequest() { }

    public Guid RequesterUserId { get; private set; }
    public string Name { get; private set; } = "";
    public string Subdomain { get; private set; } = "";
    public Guid CategoryId { get; private set; }
    public string Area { get; private set; } = "";
    public string Tagline { get; private set; } = "";
    public HostingMode HostingMode { get; private set; }
    public string? ExternalUrl { get; private set; }
    public string Message { get; private set; } = "";
    public RequestStatus Status { get; private set; } = RequestStatus.Submitted;
    /// <summary>The reply shown to the requester: payment instructions when approved, the reason when rejected.</summary>
    public string ReviewNote { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Guid? BusinessId { get; private set; }

    public static BusinessRequest Create(
        Guid requesterId, string name, string subdomain, Guid categoryId, string area, string tagline,
        HostingMode hostingMode, string? externalUrl, string? message, DateTimeOffset now)
    {
        message = (message ?? "").Trim();
        if (message.Length > MaxMessage) throw new DomainException($"The message can be at most {MaxMessage} characters.");
        // Business.Register holds the rules for names, subdomains, areas and URLs, so a bad request fails here, not at approval.
        var check = Business.Register(
            name, subdomain, categoryId, area, tagline, [], SiteSource.Template, hostingMode, externalUrl, now);
        return new BusinessRequest
        {
            RequesterUserId = requesterId,
            Name = check.Name,
            Subdomain = check.Subdomain,
            CategoryId = categoryId,
            Area = check.Area,
            Tagline = check.Tagline,
            HostingMode = hostingMode,
            ExternalUrl = check.ExternalUrl,
            Message = message,
            CreatedAt = now
        };
    }

    public bool IsOpen => Status == RequestStatus.Submitted;

    public void Approve(Guid businessId, string? note, DateTimeOffset now)
    {
        EnsureOpen();
        Status = RequestStatus.Approved;
        BusinessId = businessId;
        ReviewNote = CleanNote(note);
        ReviewedAt = now;
    }

    public void Reject(string? note, DateTimeOffset now)
    {
        EnsureOpen();
        var cleaned = CleanNote(note);
        if (cleaned.Length == 0) throw new DomainException("Give a reason so the person knows what to change.");
        Status = RequestStatus.Rejected;
        ReviewNote = cleaned;
        ReviewedAt = now;
    }

    private void EnsureOpen()
    {
        if (!IsOpen) throw new DomainException("This request was already reviewed.");
    }

    private static string CleanNote(string? note)
    {
        note = (note ?? "").Trim();
        if (note.Length > MaxMessage) throw new DomainException($"The note can be at most {MaxMessage} characters.");
        return note;
    }
}
