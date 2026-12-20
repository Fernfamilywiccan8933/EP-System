using System.Security.Cryptography;
using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Bids;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Tenders;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.Infrastructure.Bids;

internal sealed class BidDocumentService(
    ApplicationDbContext db, ITenantContext tenant, IRequestContext request, IUnitOfWork unitOfWork,
    IAuditService audit, BidDocumentEncryption encryption, TimeProvider clock) : IBidDocumentService
{
    public async Task<BidWorkspace> GetWorkspaceAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken)
    {
        RequireSupplier(supplierId);
        var receipt = await db.Bids.Where(bid => bid.SupplierId == supplierId && bid.TenderId == tenderId)
            .Select(bid => new BidReceipt(bid.Id, bid.TenderId, bid.SupplierId, bid.SubmittedAtUtc))
            .SingleOrDefaultAsync(cancellationToken);

        if (receipt is null && !await PublishedTenderService.EligibleTenders(db, supplierId, clock.GetUtcNow())
                .AnyAsync(item => item.Tender.Id == tenderId, cancellationToken))
        {
            throw NotFound();
        }

        if (receipt is not null)
        {
            var stored = await db.BidPriceQuotes.AsNoTracking().SingleOrDefaultAsync(quote =>
                quote.TenderId == tenderId && quote.BidId == receipt.Id, cancellationToken);
            if (stored is not null) receipt = receipt with { Quote = encryption.DecryptQuote(stored) };
        }

        var files = await db.BidDocuments.Where(document => document.SupplierId == supplierId && document.TenderId == tenderId)
            .Select(document => new { document.Id, document.Envelope, document.UploadedAtUtc }).ToListAsync(cancellationToken);
        return new BidWorkspace(receipt, files.Select(file =>
            new BidDocumentReceipt(file.Id, file.Envelope.ToString(), file.UploadedAtUtc)).ToArray());
    }

    public async Task<BidDocumentReceipt> UploadAsync(Guid supplierId, Guid tenderId, BidEnvelope envelope,
        Stream content, CancellationToken cancellationToken)
    {
        var userId = RequireSupplier(supplierId);
        using var file = await ReadPdfAsync(content, cancellationToken);
        await BidWriteLock.AcquireAsync(db, supplierId, tenderId, cancellationToken);
        var tender = await PublishedTenderService.EligibleTenders(db, supplierId, clock.GetUtcNow())
            .Where(item => item.Tender.Id == tenderId)
            .Select(item => new { item.Tender.GovernmentEntityId, item.Tender.SubmissionDeadlineUtc })
            .SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();

        if (clock.GetUtcNow() >= tender.SubmissionDeadlineUtc)
        {
            throw new AppException(409, ErrorCodes.BidDeadlinePassed, "The bid submission deadline has passed.");
        }

        if (await db.Bids.AnyAsync(bid => bid.SupplierId == supplierId && bid.TenderId == tenderId, cancellationToken))
        {
            throw new AppException(409, ErrorCodes.BidAlreadySubmitted, "Your organization already submitted a final bid for this tender.");
        }

        var document = await FindDocument(supplierId, tenderId, envelope).SingleOrDefaultAsync(cancellationToken);
        if (document is null)
        {
            document = new BidDocument
            {
                Id = Guid.NewGuid(), SupplierId = supplierId, GovernmentEntityId = tender.GovernmentEntityId,
                TenderId = tenderId, Envelope = envelope,
            };
            db.BidDocuments.Add(document);
        }

        document.EncryptedContent = encryption.Encrypt(document, file.GetBuffer().AsSpan(0, (int)file.Length));
        var now = clock.GetUtcNow();
        document.UploadedAtUtc = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.InsufficientPrivilege })
        {
            throw new AppException(409, ErrorCodes.BidSubmissionUnavailable, "Bid submission is no longer available for this tender.");
        }

        StageAudit(document, userId, null, AuditActions.Supplier.BidDocumentUploaded);
        await db.SaveChangesAsync(cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
        return new BidDocumentReceipt(document.Id, document.Envelope.ToString(), document.UploadedAtUtc);
    }

    public async Task<BidDocumentDownload> DownloadAsync(Guid supplierId, Guid tenderId, BidEnvelope envelope,
        CancellationToken cancellationToken)
    {
        var userId = RequireSupplier(supplierId);
        var document = await FindDocument(supplierId, tenderId, envelope).AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
        var bidId = await db.Bids.Where(bid => bid.SupplierId == supplierId && bid.TenderId == tenderId)
            .Select(bid => (Guid?)bid.Id).SingleOrDefaultAsync(cancellationToken);
        byte[] content;
        try
        {
            content = encryption.Decrypt(document);
        }
        catch (CryptographicException)
        {
            throw new AppException(503, ErrorCodes.BidDocumentStorageUnavailable, "Bid document storage is unavailable.");
        }

        StageAudit(document, userId, bidId, AuditActions.Supplier.BidDocumentDownloaded);
        await db.SaveChangesAsync(cancellationToken);
        // Persist the authorized access before releasing any plaintext to the response.
        await unitOfWork.CommitAsync(cancellationToken);
        return new BidDocumentDownload($"{document.Envelope.ToString().ToLowerInvariant()}.pdf", content);
    }

    private IQueryable<BidDocument> FindDocument(Guid supplierId, Guid tenderId, BidEnvelope envelope) =>
        db.BidDocuments.Where(document => document.SupplierId == supplierId && document.TenderId == tenderId
            && document.Envelope == envelope);

    private Guid RequireSupplier(Guid supplierId)
    {
        unitOfWork.EnsureSupplierTransaction();
        return tenant.SupplierOrganizationId == supplierId && request.UserId is { } userId
            ? userId
            : throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
    }

    private void StageAudit(BidDocument document, Guid userId, Guid? bidId, string action)
    {
        audit.Stage(new AuditEntry(action, nameof(BidDocument), document.Id.ToString("D"), userId,
            document.GovernmentEntityId, JsonSerializer.Serialize(new
            {
                supplierId = document.SupplierId,
                tenderId = document.TenderId,
                documentId = document.Id,
                bidId,
                envelope = document.Envelope.ToString(),
                outcome = "allowed",
            }), request.IpAddress, request.CorrelationId));
    }

    private static AppException NotFound() => new(404, ErrorCodes.NotFound, "Resource was not found.");

    private static async Task<MemoryStream> ReadPdfAsync(Stream content, CancellationToken cancellationToken)
    {
        var file = new MemoryStream();
        try
        {
            var buffer = new byte[64 * 1024];
            int count;
            while ((count = await content.ReadAsync(buffer, cancellationToken)) != 0)
            {
                if (file.Length + count > IBidDocumentService.MaxBytes)
                {
                    throw new AppException(413, ErrorCodes.BidDocumentTooLarge, "Bid documents must be 5 MiB or smaller.");
                }

                file.Write(buffer, 0, count);
            }

            if (!file.GetBuffer().AsSpan(0, (int)file.Length).StartsWith("%PDF-"u8))
            {
                throw new AppException(400, ErrorCodes.BidDocumentInvalid, "Upload a PDF document.");
            }

            return file;
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }
}
