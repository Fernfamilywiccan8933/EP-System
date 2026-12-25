namespace EProcurement.Domain.Bids;

public sealed class TechnicalBidEvaluation
{
    public const int PassingScore = 70;

    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid BidId { get; init; }
    public bool Passed { get; set; }
    public decimal? QualityScore { get; set; }
    public string Notes { get; set; } = "";
    public Guid ReviewerUserId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

public sealed class FinancialBidEvaluation
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid BidId { get; init; }
    public decimal Price { get; set; }
    public string Notes { get; set; } = "";
    public Guid ReviewerUserId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

public sealed class FinancialOpening
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid OpenedByUserId { get; init; }
    public DateTimeOffset OpenedAtUtc { get; init; }
    public string Currency { get; init; } = "";
}
