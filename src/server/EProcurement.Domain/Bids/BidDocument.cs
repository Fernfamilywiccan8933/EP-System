namespace EProcurement.Domain.Bids;

public enum BidEnvelope
{
    Technical = 1,
    Financial = 2,
}

public sealed class BidDocument
{
    public Guid Id { get; init; }
    public Guid SupplierId { get; init; }
    public Guid GovernmentEntityId { get; init; }
    public Guid TenderId { get; init; }
    public BidEnvelope Envelope { get; init; }
    public byte[] EncryptedContent { get; set; } = [];
    public DateTimeOffset UploadedAtUtc { get; set; }
}
