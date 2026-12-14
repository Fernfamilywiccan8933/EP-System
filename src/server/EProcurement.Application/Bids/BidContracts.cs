namespace EProcurement.Application.Bids;

public sealed record BidReceipt(Guid Id, Guid TenderId, Guid SupplierId, DateTimeOffset SubmittedAtUtc);

public interface IBidService
{
    Task<BidReceipt> SubmitAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken);
    Task<BidReceipt> GetOwnAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken);
}
