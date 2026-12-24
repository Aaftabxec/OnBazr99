namespace OnBazr.Domain.Businesses;

public class BusinessMember
{
    private BusinessMember() { }
    public BusinessMember(Guid businessId, Guid userId, DateTimeOffset addedAt)
    {
        BusinessId = businessId;
        UserId = userId;
        AddedAt = addedAt;
    }

    public Guid BusinessId { get; private set; }
    public Guid UserId { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }
}
