using EProcurement.Domain.Bids;

namespace EProcurement.Application.Bids;

public sealed record BidDocumentReceipt(Guid Id, string Envelope, DateTimeOffset UploadedAtUtc);

public sealed record BidDocumentDownload(string FileName, byte[] Content);

public sealed record BidWorkspace(BidReceipt? Receipt, IReadOnlyList<BidDocumentReceipt> Documents);

public interface IBidDocumentService
{
    const int MaxBytes = 5 * 1024 * 1024;

    Task<BidWorkspace> GetWorkspaceAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken);
    Task<BidDocumentReceipt> UploadAsync(Guid supplierId, Guid tenderId, BidEnvelope envelope,
        Stream content, CancellationToken cancellationToken);
    Task<BidDocumentDownload> DownloadAsync(Guid supplierId, Guid tenderId, BidEnvelope envelope,
        CancellationToken cancellationToken);
}
