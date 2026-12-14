namespace EProcurement.Domain.Bids;

public sealed class Bid
{
    public Guid Id { get; init; }
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid SupplierId { get; init; }
    public Guid SubmittedByUserId { get; init; }
    public DateTimeOffset SubmittedAtUtc { get; init; }
}
