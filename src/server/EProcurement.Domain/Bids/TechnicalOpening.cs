namespace EProcurement.Domain.Bids;

public sealed class TechnicalOpening
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid OpenedByUserId { get; init; }
    public DateTimeOffset OpenedAtUtc { get; init; }
}

public sealed class TenderCommitteeMember
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid EntityMembershipId { get; init; }
    public bool CanReviewTechnical { get; set; }
    public bool CanReviewFinancial { get; set; }
}
