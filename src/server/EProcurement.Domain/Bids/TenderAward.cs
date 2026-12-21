namespace EProcurement.Domain.Bids;

public sealed class TenderAward
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid ScoringRunId { get; init; }
    public Guid BidId { get; init; }
    public Guid SupplierId { get; init; }
    public Guid ApprovedByUserId { get; init; }
    public DateTimeOffset AwardedAtUtc { get; init; }
    public required string Reason { get; init; }
    public required string SupplierNameEn { get; init; }
    public string? SupplierNameAr { get; init; }
    public required string TenderTitleEn { get; init; }
    public required string TenderTitleAr { get; init; }
}
