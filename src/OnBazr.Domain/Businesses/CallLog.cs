using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

/// <summary>What a staff member wrote down after calling a business.</summary>
public class CallLog : Entity
{
    public Guid BusinessId { get; private set; }
    public Guid CalledByUserId { get; private set; }
    /// <summary>The name at the time of the call, so the history stays readable if the staff account is removed.</summary>
    public string CalledBy { get; private set; } = "";
    public DateTimeOffset CalledOn { get; private set; }
    public string Phone { get; private set; } = "";
    public string Remark { get; private set; } = "";

    private CallLog() { }

    public static CallLog Create(Guid businessId, Guid userId, string calledBy, string phone, string remark, DateTimeOffset calledOn) =>
        new() { BusinessId = businessId, CalledByUserId = userId, CalledBy = calledBy, Phone = phone, Remark = remark, CalledOn = calledOn };
}
