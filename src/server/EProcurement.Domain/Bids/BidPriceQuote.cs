namespace EProcurement.Domain.Bids;

public sealed class BidPriceQuote
{
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public Guid BidId { get; init; }
    public required byte[] EncryptedContent { get; init; }
}
