using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Bids;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Persistence.Configurations;
using EProcurement.Infrastructure.Tenders;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.Infrastructure.Bids;

internal sealed class BidService(
    ApplicationDbContext db, ITenantContext tenant, IRequestContext request, IUnitOfWork unitOfWork, BidDocumentEncryption encryption, TimeProvider clock)
    : IBidService
{
    public async Task<BidReceipt> SubmitAsync(Guid supplierId, Guid tenderId, SubmitBidRequest? submission, CancellationToken cancellationToken)
    {
        var userId = RequireSupplier(supplierId);
        await BidWriteLock.AcquireAsync(db, supplierId, tenderId, cancellationToken);
        var tender = await PublishedTenderService.EligibleTenders(db, supplierId, clock.GetUtcNow())
            .Where(item => item.Tender.Id == tenderId)
            .Select(item => new { item.Tender.GovernmentEntityId, item.Tender.SubmissionDeadlineUtc, item.Tender.RequirementsJson })
            .SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();

        var now = clock.GetUtcNow();
        if (now >= tender.SubmissionDeadlineUtc)
        {
            throw new AppException(409, ErrorCodes.BidDeadlinePassed, "The bid submission deadline has passed.");
        }

        if (await db.Bids.AnyAsync(bid => bid.SupplierId == supplierId && bid.TenderId == tenderId, cancellationToken))
        {
            throw new AppException(409, ErrorCodes.BidAlreadySubmitted, "Your organization already submitted a final bid for this tender.");
        }

        var documentCount = await db.BidDocuments.CountAsync(document => document.SupplierId == supplierId
            && document.TenderId == tenderId, cancellationToken);
        if (documentCount != 2)
        {
            throw new AppException(409, ErrorCodes.BidDocumentsRequired, "Upload both technical and financial documents before submitting.");
        }

        var requirements = TenderService.ReadRequirements(tender.RequirementsJson);
        var quote = requirements is null ? null : BidPricing.Calculate(requirements, submission?.UnitPrices);
        if (requirements is null && submission?.UnitPrices is { Count: > 0 })
            throw new AppException(400, ErrorCodes.FinancialEvaluationInvalid, "This tender does not accept itemized pricing.");

        var bid = new Bid
        {
            Id = Guid.NewGuid(),
            GovernmentEntityId = tender.GovernmentEntityId,
            SupplierId = supplierId,
            TenderId = tenderId,
            SubmittedByUserId = userId,
            SubmittedAtUtc = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero),
        };
        db.Bids.Add(bid);
        if (quote is not null) db.BidPriceQuotes.Add(encryption.EncryptQuote(bid, quote));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: BidConfiguration.OneBidPerSupplierAndTender })
        {
            throw new AppException(409, ErrorCodes.BidAlreadySubmitted, "Your organization already submitted a final bid for this tender.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.InsufficientPrivilege })
        {
            throw new AppException(409, ErrorCodes.BidSubmissionUnavailable, "Bid submission is no longer available for this tender.");
        }

        await unitOfWork.CommitAsync(cancellationToken);
        return new BidReceipt(bid.Id, tenderId, supplierId, bid.SubmittedAtUtc, quote);
    }

    public async Task<BidReceipt> GetOwnAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken)
    {
        RequireSupplier(supplierId);
        var receipt = await db.Bids.AsNoTracking().Where(bid => bid.SupplierId == supplierId && bid.TenderId == tenderId)
            .Select(bid => new BidReceipt(bid.Id, bid.TenderId, bid.SupplierId, bid.SubmittedAtUtc))
            .SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
        var stored = await db.BidPriceQuotes.AsNoTracking().SingleOrDefaultAsync(quote =>
            quote.TenderId == tenderId && quote.BidId == receipt.Id, cancellationToken);
        return receipt with { Quote = stored is null ? null : encryption.DecryptQuote(stored) };
    }

    private Guid RequireSupplier(Guid supplierId)
    {
        unitOfWork.EnsureSupplierTransaction();
        return tenant.SupplierOrganizationId == supplierId && request.UserId is { } userId
            ? userId
            : throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
    }

    private static AppException NotFound() => new(404, ErrorCodes.NotFound, "Resource was not found.");
}
