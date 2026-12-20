namespace EProcurement.Domain.Bids;

public sealed class OfficialScoringRun
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid Id { get; init; }
    public Guid RunByUserId { get; init; }
    public DateTimeOffset RunAtUtc { get; init; }
    public required string SnapshotJson { get; init; }
}
