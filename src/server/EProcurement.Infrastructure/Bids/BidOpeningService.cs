using System.Security.Cryptography;
using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Bids;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Tenders;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EProcurement.Infrastructure.Bids;

internal sealed class BidOpeningService(
    ApplicationDbContext db, ITenantContext tenant, IRequestContext request, IUnitOfWork unitOfWork,
    IPermissionEvaluator permissions, IAuditService audit, BidDocumentEncryption encryption, TimeProvider clock) : IBidOpeningService, IBidEvaluationService
{
    public async Task<IReadOnlyList<TenderCommitteeMemberResponse>> ListCommitteeAsync(
        Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        RequireActor(entityId);
        await GetTenderAsync(entityId, tenderId, cancellationToken);
        return await (from assignment in Committee(entityId, tenderId)
                      join membership in db.EntityMemberships on assignment.EntityMembershipId equals membership.Id
                      join user in db.Users on membership.UserId equals user.Id
                      where membership.Status == MembershipStatus.Active && !user.IsDisabled
                      orderby user.Email
                      select new TenderCommitteeMemberResponse(membership.Id, user.Email!, assignment.CanReviewTechnical, assignment.CanReviewFinancial)).ToListAsync(cancellationToken);
    }

    public async Task<TenderCommitteeMemberResponse> AssignAsync(
        Guid entityId, Guid tenderId, AssignCommitteeMemberRequest assignment, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        if (!assignment.CanReviewTechnical && !assignment.CanReviewFinancial)
            throw new AppException(400, ErrorCodes.Validation, "Select at least one reviewer role.");

        await LockTenderAsync(entityId, tenderId, cancellationToken);
        var normalizedEmail = assignment.Email.Trim().ToUpperInvariant();
        var member = await (from membership in db.EntityMemberships
                            join user in db.Users on membership.UserId equals user.Id
                            where membership.GovernmentEntityId == entityId && membership.Status == MembershipStatus.Active
                                && user.NormalizedEmail == normalizedEmail && !user.IsDisabled
                            select new TenderCommitteeMemberResponse(membership.Id, user.Email!, assignment.CanReviewTechnical,
                                assignment.CanReviewFinancial))
            .SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();

        var existing = await Committee(entityId, tenderId)
            .SingleOrDefaultAsync(item => item.EntityMembershipId == member.MembershipId, cancellationToken);
        if (existing is not null && existing.CanReviewTechnical == member.CanReviewTechnical
            && existing.CanReviewFinancial == member.CanReviewFinancial)
            return member;

        if (existing is null)
        {
            existing = new TenderCommitteeMember
            {
                GovernmentEntityId = entityId, TenderId = tenderId, EntityMembershipId = member.MembershipId,
            };
            db.TenderCommitteeMembers.Add(existing);
        }
        existing.CanReviewTechnical = member.CanReviewTechnical;
        existing.CanReviewFinancial = member.CanReviewFinancial;
        StageAudit(AuditActions.Entity.CommitteeMemberAssigned, nameof(Tender), tenderId, actor, entityId,
            new { membershipId = member.MembershipId, member.CanReviewTechnical, member.CanReviewFinancial });
        await db.SaveChangesAsync(cancellationToken);
        return member;
    }

    public async Task RemoveAsync(Guid entityId, Guid tenderId, Guid membershipId, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        await LockTenderAsync(entityId, tenderId, cancellationToken);
        var member = await Committee(entityId, tenderId)
            .SingleOrDefaultAsync(item => item.EntityMembershipId == membershipId, cancellationToken) ?? throw NotFound();
        db.TenderCommitteeMembers.Remove(member);
        StageAudit(AuditActions.Entity.CommitteeMemberRemoved, nameof(Tender), tenderId, actor, entityId, new { membershipId });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TechnicalOpeningResponse> GetOpeningAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        if (!await HasEntityPermissionAsync(actor, entityId, PermissionNames.EntityBidsOpen, cancellationToken)
            && !await HasEntityPermissionAsync(actor, entityId, PermissionNames.EntityTendersManageCommittee, cancellationToken))
        {
            await RequireReviewerAsync(entityId, tenderId, actor, null, cancellationToken);
        }

        await GetTenderAsync(entityId, tenderId, cancellationToken);
        return new TechnicalOpeningResponse(await OpenedAtAsync(entityId, tenderId, cancellationToken));
    }

    public async Task<TechnicalOpeningResponse> OpenTechnicalAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        var tender = await LockTenderAsync(entityId, tenderId, cancellationToken);
        var now = clock.GetUtcNow();
        if (tender.Status != TenderStatus.Published || now < tender.SubmissionDeadlineUtc)
        {
            throw BeforeDeadline();
        }

        if (await OpenedAtAsync(entityId, tenderId, cancellationToken) is { } openedAt)
        {
            return new TechnicalOpeningResponse(openedAt);
        }

        now = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
        db.TechnicalOpenings.Add(new TechnicalOpening
        {
            GovernmentEntityId = entityId, TenderId = tenderId, OpenedByUserId = actor, OpenedAtUtc = now,
        });
        StageAudit(AuditActions.Entity.TechnicalOpeningReleased, nameof(Tender), tenderId, actor, entityId, new { envelope = "Technical" });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.InsufficientPrivilege })
        {
            throw BeforeDeadline();
        }

        return new TechnicalOpeningResponse(now);
    }

    public async Task<TenderPage<TechnicalBidResponse>> ListTechnicalAsync(
        Guid entityId, Guid tenderId, int page, CancellationToken cancellationToken)
    {
        await EnableTechnicalAccessAsync(entityId, tenderId, cancellationToken);
        var rows = await db.Bids.Where(bid => bid.GovernmentEntityId == entityId && bid.TenderId == tenderId)
            .OrderBy(bid => bid.SubmittedAtUtc).ThenBy(bid => bid.Id)
            .Skip(TenderPagination.Offset(page)).Take(TenderPagination.PageSize + 1)
            .Select(bid => new TechnicalBidResponse(bid.Id, bid.SubmittedAtUtc,
                db.BidDocuments.Any(document => document.TenderId == tenderId
                    && document.SupplierId == bid.SupplierId && document.Envelope == BidEnvelope.Technical),
                db.TechnicalBidEvaluations.Where(item => item.GovernmentEntityId == entityId && item.TenderId == tenderId && item.BidId == bid.Id)
                    .Select(item => new TechnicalEvaluationResponse(item.Passed, item.QualityScore, item.Notes)).SingleOrDefault()))
            .ToListAsync(cancellationToken);
        return TenderPagination.ToPage(rows);
    }

    public async Task<BidDocumentDownload> DownloadTechnicalAsync(
        Guid entityId, Guid tenderId, Guid bidId, CancellationToken cancellationToken)
    {
        var (actor, document) = await ReadReleasedDocumentAsync(entityId, tenderId, bidId, BidEnvelope.Technical, cancellationToken);
        return await DownloadAsync(document, bidId, actor, entityId, tenderId, cancellationToken);
    }

    public async Task<AdvisoryEvidence> PrepareAdvisoryAsync(Guid entityId, Guid tenderId, Guid bidId, BidEnvelope envelope,
        string language, CancellationToken cancellationToken)
    {
        var (actor, document) = await ReadReleasedDocumentAsync(entityId, tenderId, bidId, envelope, cancellationToken);
        var tender = await db.Tenders.AsNoTracking().Where(t => t.GovernmentEntityId == entityId && t.Id == tenderId)
            .Select(t => new { t.RequirementsJson, t.TechnicalChecklistJson, Description = t.Translations
                .Where(translation => translation.Language == language).Select(translation => translation.Description).FirstOrDefault() })
            .SingleAsync(cancellationToken);
        var arabic = language == "ar";
        var items = TenderService.ReadRequirements(tender.RequirementsJson)?.Items.Select(item => FormattableString.Invariant(
            $"{(arabic ? item.NameAr : item.NameEn)}: {item.Quantity} {(arabic ? item.UnitAr : item.UnitEn)}. {(arabic ? item.DescriptionAr : item.DescriptionEn)}")) ?? [];
        var checklist = envelope == BidEnvelope.Technical
            ? TenderService.ReadTechnicalChecklist(tender.TechnicalChecklistJson)?.Select(item =>
                item.Page is { } page ? FormattableString.Invariant($"[Tender PDF p. {page}] {item.Requirement}") : item.Requirement)
            : null;
        var requirements = string.Join("\n", (checklist ?? []).Concat(items.Prepend(tender.Description ?? "")));
        var file = await DownloadAsync(document, bidId, actor, entityId, tenderId, cancellationToken, purpose: "advisory");
        return new AdvisoryEvidence(envelope == BidEnvelope.Technical ? "technical" : "financial", language,
            file.Content, requirements[..Math.Min(requirements.Length, 6000)]);
    }

    private async Task<(Guid Actor, BidDocument Document)> ReadReleasedDocumentAsync(Guid entityId, Guid tenderId, Guid bidId,
        BidEnvelope envelope, CancellationToken cancellationToken)
    {
        var financial = envelope == BidEnvelope.Financial;
        var actor = financial
            ? await EnableFinancialAccessAsync(entityId, tenderId, cancellationToken)
            : await EnableTechnicalAccessAsync(entityId, tenderId, cancellationToken);
        var bids = financial ? PassedBids(entityId, tenderId) : BidFor(entityId, tenderId);
        var bid = await bids.AsNoTracking().SingleOrDefaultAsync(item => item.Id == bidId, cancellationToken) ?? throw NotFound();
        var document = await DocumentsFor(bid, envelope).AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
        return (actor, document);
    }

    private async Task<BidDocumentDownload> DownloadAsync(BidDocument document, Guid bidId, Guid actor, Guid entityId,
        Guid tenderId, CancellationToken cancellationToken, string purpose = "download")
    {
        byte[] content;
        try
        {
            content = encryption.Decrypt(document);
        }
        catch (CryptographicException)
        {
            throw new AppException(503, ErrorCodes.BidDocumentStorageUnavailable, "Bid document storage is unavailable.");
        }

        var technical = document.Envelope == BidEnvelope.Technical;
        var action = technical ? AuditActions.Entity.TechnicalDocumentDownloaded : AuditActions.Entity.FinancialDocumentDownloaded;
        StageAudit(action, nameof(BidDocument), document.Id, actor, entityId,
            new { tenderId, bidId, documentId = document.Id, envelope = document.Envelope.ToString(), purpose, outcome = "allowed" });
        await db.SaveChangesAsync(cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
        return new BidDocumentDownload(technical ? "technical.pdf" : "financial.pdf", content);
    }

    public async Task<EvaluationWorkspaceResponse> GetWorkspaceAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        var canOpen = await HasEntityPermissionAsync(actor, entityId, PermissionNames.EntityBidsOpen, cancellationToken);
        var canManage = await HasEntityPermissionAsync(actor, entityId, PermissionNames.EntityTendersManageCommittee, cancellationToken);
        var canReviewTechnical = await IsReviewerAsync(entityId, tenderId, actor, BidEnvelope.Technical, cancellationToken);
        var canReviewFinancial = await IsReviewerAsync(entityId, tenderId, actor, BidEnvelope.Financial, cancellationToken);
        if (!canOpen && !canManage && !canReviewTechnical && !canReviewFinancial) throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        await GetTenderAsync(entityId, tenderId, cancellationToken);
        var technical = await OpenedAtAsync(entityId, tenderId, cancellationToken);
        var financial = await FinancialOpeningFor(entityId, tenderId).SingleOrDefaultAsync(cancellationToken);
        var requirements = await db.Tenders.Where(item => item.GovernmentEntityId == entityId && item.Id == tenderId)
            .Select(item => item.RequirementsJson).SingleAsync(cancellationToken);
        var locked = false;
        if (financial is not null && canReviewFinancial)
        {
            await EnableFinancialAccessAsync(entityId, tenderId, cancellationToken);
            locked = await db.OfficialScoringRuns.AnyAsync(run => run.GovernmentEntityId == entityId && run.TenderId == tenderId, cancellationToken);
        }

        return new EvaluationWorkspaceResponse(technical, financial?.OpenedAtUtc, financial?.Currency, canReviewTechnical, canReviewFinancial, canOpen, canManage,
            TenderService.ReadRequirements(requirements)?.Currency, locked);
    }

    public async Task<TechnicalEvaluationResponse> SaveTechnicalAsync(
        Guid entityId, Guid tenderId, Guid bidId, TechnicalEvaluationRequest evaluation, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        await RequireReviewerAsync(entityId, tenderId, actor, BidEnvelope.Technical, cancellationToken);
        await LockTenderAsync(entityId, tenderId, cancellationToken);
        await EnableTechnicalAccessAsync(entityId, tenderId, cancellationToken);

        if (await FinancialOpeningFor(entityId, tenderId).AnyAsync(cancellationToken))
            throw new AppException(409, ErrorCodes.TechnicalEvaluationLocked, "Technical evaluations are locked after financial opening.");

        if (evaluation.Passed is null || (evaluation.Passed.Value
            ? evaluation.QualityScore is not { } score || score < 0 || score > 100 || decimal.Round(score, 2) != score
            : evaluation.QualityScore is not null))
        {
            throw new AppException(400, ErrorCodes.TechnicalEvaluationInvalid, "For a passing bid, enter a quality score from 0 to 100 with up to two decimal places.");
        }

        var bid = await BidFor(entityId, tenderId).SingleOrDefaultAsync(bid => bid.Id == bidId, cancellationToken) ?? throw NotFound();
        if (evaluation.Passed.Value && !await DocumentsFor(bid, BidEnvelope.Technical).AnyAsync(cancellationToken))
            throw new AppException(409, ErrorCodes.EvaluationFileRequired, "The file must be available before recording this evaluation.");

        var saved = await TechnicalEvaluationsFor(entityId, tenderId).SingleOrDefaultAsync(item => item.BidId == bidId, cancellationToken);
        if (saved is null)
        {
            saved = new TechnicalBidEvaluation { GovernmentEntityId = entityId, TenderId = tenderId, BidId = bidId };
            db.TechnicalBidEvaluations.Add(saved);
        }
        saved.Passed = evaluation.Passed.Value;
        saved.QualityScore = evaluation.QualityScore;
        saved.Notes = evaluation.Notes?.Trim() ?? "";
        saved.ReviewerUserId = actor;
        saved.RecordedAtUtc = clock.GetUtcNow();
        StageAudit(AuditActions.Entity.TechnicalEvaluationRecorded, nameof(Bid), bidId, actor, entityId, new { tenderId, saved.Passed });
        await db.SaveChangesAsync(cancellationToken);
        return new TechnicalEvaluationResponse(saved.Passed, saved.QualityScore, saved.Notes);
    }

    public async Task<EvaluationWorkspaceResponse> OpenFinancialAsync(
        Guid entityId, Guid tenderId, string? currency, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        if (!await HasEntityPermissionAsync(actor, entityId, PermissionNames.EntityBidsOpen, cancellationToken))
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        var tender = await LockTenderAsync(entityId, tenderId, cancellationToken);
        if (await FinancialOpeningFor(entityId, tenderId).AnyAsync(cancellationToken))
            return await GetWorkspaceAsync(entityId, tenderId, cancellationToken);
        if (await OpenedAtAsync(entityId, tenderId, cancellationToken) is not { } technicalOpenedAt)
            throw new AppException(409, ErrorCodes.FinancialOpeningIncomplete, "Complete the technical reviews before financial opening.");

        // This route needs only an aggregate over the tender's final bids, including for an officer outside the committee.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('app.current_financial_opening_tender', {tenderId.ToString("D")}, true)", cancellationToken);
        var reviews = TechnicalEvaluationsFor(entityId, tenderId);
        var missing = await BidFor(entityId, tenderId).AnyAsync(bid => !reviews.Any(review => review.BidId == bid.Id), cancellationToken);
        if (missing || !await reviews.AnyAsync(review => review.Passed, cancellationToken))
            throw new AppException(409, ErrorCodes.FinancialOpeningIncomplete, "Review every final bid and pass at least one before financial opening.");

        var now = clock.GetUtcNow();
        now = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
        var tenderCurrency = TenderService.ReadRequirements(tender.RequirementsJson)?.Currency;
        currency = currency?.ToUpperInvariant();
        if ((tenderCurrency is null && !TenderRequirements.ValidCurrency(currency))
            || (tenderCurrency is not null && currency is not null && currency != tenderCurrency))
            throw new AppException(400, ErrorCodes.FinancialEvaluationInvalid, "Use the tender currency for financial opening.");

        var opening = new FinancialOpening
        {
            GovernmentEntityId = entityId, TenderId = tenderId, OpenedByUserId = actor,
            OpenedAtUtc = now < technicalOpenedAt ? technicalOpenedAt : now, Currency = (tenderCurrency ?? currency)!,
        };
        db.FinancialOpenings.Add(opening);
        StageAudit(AuditActions.Entity.FinancialOpeningReleased, nameof(Tender), tenderId, actor, entityId, new { opening.Currency });
        await db.SaveChangesAsync(cancellationToken);
        return await GetWorkspaceAsync(entityId, tenderId, cancellationToken);
    }

    public async Task<TenderPage<FinancialBidResponse>> ListFinancialAsync(
        Guid entityId, Guid tenderId, int page, CancellationToken cancellationToken)
    {
        await EnableFinancialAccessAsync(entityId, tenderId, cancellationToken);
        var rows = await (from bid in PassedBids(entityId, tenderId)
                          orderby bid.SubmittedAtUtc, bid.Id
                          select new FinancialBidResponse(bid.Id, bid.SubmittedAtUtc,
                              db.BidDocuments.Any(file => file.GovernmentEntityId == entityId && file.TenderId == tenderId
                                  && file.SupplierId == bid.SupplierId && file.Envelope == BidEnvelope.Financial),
                              db.FinancialBidEvaluations.Where(item => item.GovernmentEntityId == entityId && item.TenderId == tenderId
                                  && item.BidId == bid.Id).Select(item => new FinancialEvaluationResponse(item.Price, item.Notes)).SingleOrDefault()))
            .Skip(TenderPagination.Offset(page)).Take(TenderPagination.PageSize + 1).ToListAsync(cancellationToken);
        var pageResult = TenderPagination.ToPage(rows);
        var ids = pageResult.Items.Select(row => row.Id).ToArray();
        var quotes = await db.BidPriceQuotes.AsNoTracking()
            .Where(quote => quote.GovernmentEntityId == entityId && quote.TenderId == tenderId && ids.Contains(quote.BidId))
            .ToDictionaryAsync(quote => quote.BidId, encryption.DecryptQuote, cancellationToken);
        return pageResult with { Items = pageResult.Items.Select(row => row with { Quote = quotes.GetValueOrDefault(row.Id) }).ToArray() };
    }

    public async Task<FinancialEvaluationResponse> SaveFinancialAsync(
        Guid entityId, Guid tenderId, Guid bidId, FinancialEvaluationRequest evaluation, CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        await RequireReviewerAsync(entityId, tenderId, actor, BidEnvelope.Financial, cancellationToken);
        var tender = await LockTenderAsync(entityId, tenderId, cancellationToken);
        await EnableFinancialAccessAsync(entityId, tenderId, cancellationToken);
        if (await db.OfficialScoringRuns.AnyAsync(item => item.GovernmentEntityId == entityId && item.TenderId == tenderId, cancellationToken))
            throw new AppException(409, "official_scoring_locked", "Financial reviews are locked after official scoring.");

        var bid = await PassedBids(entityId, tenderId).SingleOrDefaultAsync(bid => bid.Id == bidId, cancellationToken) ?? throw NotFound();
        var encrypted = await db.BidPriceQuotes.AsNoTracking().SingleOrDefaultAsync(quote =>
            quote.GovernmentEntityId == entityId && quote.TenderId == tenderId && quote.BidId == bidId, cancellationToken);
        var quote = encrypted is null ? null : encryption.DecryptQuote(encrypted);
        if (tender.RequiresItemizedQuote && (quote is null || (evaluation.Price is { } supplied && supplied != quote.Total)))
            throw new AppException(400, ErrorCodes.FinancialEvaluationInvalid, "Use the submitted itemized quote total.");

        var entered = quote?.Total ?? evaluation.Price;
        if (entered is not { } price || price <= 0 || price > 9999999999999999.99m || decimal.Round(price, 2) != price)
            throw new AppException(400, ErrorCodes.FinancialEvaluationInvalid, "Enter a positive price with up to two decimal places.");

        if (!await DocumentsFor(bid, BidEnvelope.Financial).AnyAsync(cancellationToken))
            throw new AppException(409, ErrorCodes.EvaluationFileRequired, "The file must be available before recording this evaluation.");

        var saved = await db.FinancialBidEvaluations.SingleOrDefaultAsync(item => item.GovernmentEntityId == entityId
            && item.TenderId == tenderId && item.BidId == bidId, cancellationToken);
        if (saved is null)
        {
            saved = new FinancialBidEvaluation { GovernmentEntityId = entityId, TenderId = tenderId, BidId = bidId };
            db.FinancialBidEvaluations.Add(saved);
        }
        saved.Price = price;
        saved.Notes = evaluation.Notes?.Trim() ?? "";
        saved.ReviewerUserId = actor;
        saved.RecordedAtUtc = clock.GetUtcNow();
        StageAudit(AuditActions.Entity.FinancialEvaluationRecorded, nameof(Bid), bidId, actor, entityId, new { tenderId });
        await db.SaveChangesAsync(cancellationToken);
        return new FinancialEvaluationResponse(saved.Price, saved.Notes);
    }

    public async Task<BidDocumentDownload> DownloadFinancialAsync(Guid entityId, Guid tenderId, Guid bidId, CancellationToken cancellationToken)
    {
        var (actor, document) = await ReadReleasedDocumentAsync(entityId, tenderId, bidId, BidEnvelope.Financial, cancellationToken);
        return await DownloadAsync(document, bidId, actor, entityId, tenderId, cancellationToken);
    }

    private async Task<Guid> EnableFinancialAccessAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var actor = await EnableReviewerAccessAsync(entityId, tenderId, BidEnvelope.Financial, cancellationToken);
        if (!await FinancialOpeningFor(entityId, tenderId).AnyAsync(cancellationToken))
            throw new AppException(409, ErrorCodes.FinancialEnvelopeSealed, "Financial envelopes are sealed.");
        return actor;
    }

    private IQueryable<FinancialOpening> FinancialOpeningFor(Guid entityId, Guid tenderId) =>
        db.FinancialOpenings.Where(item => item.GovernmentEntityId == entityId && item.TenderId == tenderId);

    private IQueryable<TechnicalBidEvaluation> TechnicalEvaluationsFor(Guid entityId, Guid tenderId) =>
        db.TechnicalBidEvaluations.Where(item => item.GovernmentEntityId == entityId && item.TenderId == tenderId);

    private IQueryable<Bid> BidFor(Guid entityId, Guid tenderId) =>
        db.Bids.Where(bid => bid.GovernmentEntityId == entityId && bid.TenderId == tenderId);

    private IQueryable<Bid> PassedBids(Guid entityId, Guid tenderId) =>
        BidFor(entityId, tenderId).Where(bid => TechnicalEvaluationsFor(entityId, tenderId)
            .Any(item => item.BidId == bid.Id && item.Passed));

    private IQueryable<BidDocument> DocumentsFor(Bid bid, BidEnvelope envelope) =>
        db.BidDocuments.Where(file => file.GovernmentEntityId == bid.GovernmentEntityId && file.TenderId == bid.TenderId
            && file.SupplierId == bid.SupplierId && file.Envelope == envelope);

    private Task<Guid> EnableTechnicalAccessAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken) =>
        EnableReviewerAccessAsync(entityId, tenderId, BidEnvelope.Technical, cancellationToken);

    private async Task<Guid> EnableReviewerAccessAsync(Guid entityId, Guid tenderId, BidEnvelope envelope,
        CancellationToken cancellationToken)
    {
        var actor = RequireActor(entityId);
        await RequireReviewerAsync(entityId, tenderId, actor, envelope, cancellationToken);
        if (await OpenedAtAsync(entityId, tenderId, cancellationToken) is null)
        {
            throw new AppException(409, ErrorCodes.TechnicalEnvelopeSealed, "The technical envelope stays sealed until it is formally opened.");
        }

        // The database policies independently require this actor's active assignment and a formal release.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT set_config('app.current_bid_reviewer', {actor.ToString("D")}, true)", cancellationToken);
        return actor;
    }

    private async Task RequireReviewerAsync(Guid entityId, Guid tenderId, Guid actor, BidEnvelope? envelope,
        CancellationToken cancellationToken)
    {
        if (!await IsReviewerAsync(entityId, tenderId, actor, envelope, cancellationToken))
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
    }

    private Task<bool> IsReviewerAsync(Guid entityId, Guid tenderId, Guid actor, BidEnvelope? envelope,
        CancellationToken cancellationToken) =>
        (from assignment in Committee(entityId, tenderId)
         join membership in db.EntityMemberships on assignment.EntityMembershipId equals membership.Id
         join user in db.Users on membership.UserId equals user.Id
         where membership.UserId == actor && membership.Status == MembershipStatus.Active && !user.IsDisabled
            && ((envelope != BidEnvelope.Financial && assignment.CanReviewTechnical)
                || (envelope != BidEnvelope.Technical && assignment.CanReviewFinancial))
         select assignment).AnyAsync(cancellationToken);

    private Task<bool> HasEntityPermissionAsync(Guid actor, Guid entityId, string permission, CancellationToken cancellationToken) =>
        permissions.HasPermissionAsync(actor, permission, entityId, null, null, null, cancellationToken);

    private IQueryable<TenderCommitteeMember> Committee(Guid entityId, Guid tenderId) =>
        db.TenderCommitteeMembers.Where(member => member.GovernmentEntityId == entityId && member.TenderId == tenderId);

    private Task<DateTimeOffset?> OpenedAtAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken) =>
        db.TechnicalOpenings.Where(opening => opening.GovernmentEntityId == entityId && opening.TenderId == tenderId)
            .Select(opening => (DateTimeOffset?)opening.OpenedAtUtc).SingleOrDefaultAsync(cancellationToken);

    private async Task GetTenderAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        if (!await db.Tenders.AnyAsync(tender => tender.GovernmentEntityId == entityId && tender.Id == tenderId, cancellationToken))
            throw NotFound();
    }

    private async Task<Tender> LockTenderAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken) =>
        await db.Tenders.FromSql($"""
            SELECT * FROM "Tenders" WHERE "GovernmentEntityId" = {entityId} AND "Id" = {tenderId} FOR UPDATE
            """).AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();

    private Guid RequireActor(Guid entityId)
    {
        unitOfWork.EnsureEntityTransaction();
        return tenant.GovernmentEntityId == entityId && request.UserId is { } actor
            ? actor
            : throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
    }

    private void StageAudit(string action, string resource, Guid resourceId, Guid actor, Guid entityId, object metadata) =>
        audit.Stage(new AuditEntry(action, resource, resourceId.ToString("D"), actor, entityId,
            JsonSerializer.Serialize(metadata), request.IpAddress, request.CorrelationId));

    private static AppException NotFound() => new(404, ErrorCodes.NotFound, "Resource was not found.");

    private static AppException BeforeDeadline() =>
        new(409, ErrorCodes.OpeningBeforeDeadline, "The tender must be published and its submission deadline must have passed before technical opening.");
}
