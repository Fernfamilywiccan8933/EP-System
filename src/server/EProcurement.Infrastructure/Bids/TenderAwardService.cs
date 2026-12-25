using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Bids;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Tenders;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Bids;

internal sealed class TenderAwardService(ApplicationDbContext db, ITenantContext tenant, IRequestContext request,
    IUnitOfWork unitOfWork, IPermissionEvaluator permissions, IAuditService audit, TimeProvider clock) : ITenderAwardService
{
    public async Task<AwardWorkspace> GetAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        await AuthorizeAsync(entityId, tenderId, cancellationToken);
        if (!await db.Tenders.AnyAsync(tender => tender.Id == tenderId && tender.GovernmentEntityId == entityId
                && tender.Status == TenderStatus.Published, cancellationToken))
            throw NotFound();

        var run = await ReadRunAsync(entityId, tenderId, cancellationToken);
        if (run is null) return new(null, null, null);

        var saved = await FindAsync(entityId, tenderId, cancellationToken);
        if (saved is not null) return new(run, null, Map(saved));

        var leaders = run.Ranking.Where(row => row.Rank == 1).Take(2).ToArray();
        if (leaders.Length != 1) return new(run, null, null);

        var winner = await WinnerAsync(entityId, tenderId, leaders[0].BidId, cancellationToken);
        return new(run, new(leaders[0].BidId, winner.LegalName, winner.LegalNameAr), null,
            await HasReviewerConflictAsync(entityId, tenderId, cancellationToken));
    }

    public async Task<AwardDecision> AwardAsync(Guid entityId, Guid tenderId, AwardRequest decision, CancellationToken cancellationToken)
    {
        var actor = await AuthorizeAsync(entityId, tenderId, cancellationToken);
        var tender = await db.Tenders.FromSql($"""
            SELECT * FROM "Tenders" WHERE "GovernmentEntityId" = {entityId} AND "Id" = {tenderId} FOR UPDATE
            """).SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
        if (tender.Status != TenderStatus.Published) throw NotFound();

        var reason = decision.Reason.Trim();
        if (reason.Length is 0 or > 2000)
            throw new AppException(400, ErrorCodes.Validation, "Enter an award reason of up to 2,000 characters.");

        var existing = await FindAsync(entityId, tenderId, cancellationToken);
        if (existing is not null)
        {
            if (existing.ScoringRunId == decision.ScoringRunId && existing.Reason == reason) return Map(existing);
            throw new AppException(409, "award_already_recorded", "An award has already been recorded for this tender.");
        }

        if (await HasReviewerConflictAsync(entityId, tenderId, cancellationToken))
            throw new AppException(403, "award_reviewer_conflict", "A different award officer must decide this award because you reviewed bids on this tender.");

        var run = await ReadRunAsync(entityId, tenderId, cancellationToken);
        if (run is null || run.Id != decision.ScoringRunId)
            throw new AppException(409, "award_scoring_required", "Review the saved official scoring results before awarding.");

        var leaders = run.Ranking.Where(row => row.Rank == 1).Take(2).ToArray();
        if (leaders.Length != 1)
            throw new AppException(409, "award_tied", "An award requires a single first-ranked bid.");

        var bidId = leaders[0].BidId;
        var winner = await WinnerAsync(entityId, tenderId, bidId, cancellationToken);
        await db.Entry(tender).Collection(item => item.Translations).LoadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var award = new TenderAward
        {
            GovernmentEntityId = entityId, TenderId = tenderId, BidId = bidId, ScoringRunId = run.Id,
            SupplierId = winner.Id, SupplierNameEn = winner.LegalName, SupplierNameAr = winner.LegalNameAr,
            TenderTitleEn = tender.Translations.Single(item => item.Language == "en").Title,
            TenderTitleAr = tender.Translations.Single(item => item.Language == "ar").Title,
            ApprovedByUserId = actor, Reason = reason,
            AwardedAtUtc = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero),
        };
        db.TenderAwards.Add(award);
        audit.Stage(new AuditEntry(AuditActions.Entity.TenderAwarded, nameof(Tender), tenderId.ToString("D"),
            actor, entityId, JsonSerializer.Serialize(new { award.ScoringRunId, award.BidId, award.SupplierId }),
            request.IpAddress, request.CorrelationId));
        await db.SaveChangesAsync(cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
        return Map(award);
    }

    public async Task<TenderPage<AwardNotification>> ListNotificationsAsync(Guid supplierId, int page, CancellationToken cancellationToken)
    {
        unitOfWork.EnsureSupplierTransaction();
        if (tenant.SupplierOrganizationId != supplierId)
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");

        var rows = await db.TenderAwards.AsNoTracking().Where(award => award.SupplierId == supplierId)
            .OrderByDescending(award => award.AwardedAtUtc).ThenBy(award => award.TenderId)
            .Skip(TenderPagination.Offset(page)).Take(TenderPagination.PageSize + 1)
            .Select(award => new AwardNotification(award.TenderId, award.TenderTitleEn, award.TenderTitleAr, award.AwardedAtUtc))
            .ToListAsync(cancellationToken);
        return TenderPagination.ToPage(rows);
    }

    private Task<bool> HasReviewerConflictAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<bool>($"""SELECT public.award_reviewer_conflict({entityId}, {tenderId}) AS "Value" """)
            .SingleAsync(cancellationToken);

    private Task<TenderAward?> FindAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken) =>
        db.TenderAwards.AsNoTracking().SingleOrDefaultAsync(award => award.GovernmentEntityId == entityId && award.TenderId == tenderId,
            cancellationToken);

    private async Task<OfficialScores?> ReadRunAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var json = await db.OfficialScoringRuns.Where(run => run.GovernmentEntityId == entityId && run.TenderId == tenderId)
            .Select(run => run.SnapshotJson).SingleOrDefaultAsync(cancellationToken);
        return json is null ? null : JsonSerializer.Deserialize<OfficialScores>(json);
    }

    private async Task<EProcurement.Domain.Suppliers.Supplier> WinnerAsync(Guid entityId, Guid tenderId, Guid bidId,
        CancellationToken cancellationToken) =>
        await (from bid in db.Bids
               join supplier in db.Suppliers on bid.SupplierId equals supplier.Id
               where bid.GovernmentEntityId == entityId && bid.TenderId == tenderId && bid.Id == bidId
               select supplier).AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();

    private async Task<Guid> AuthorizeAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        unitOfWork.EnsureEntityTransaction();
        if (tenant.GovernmentEntityId != entityId || request.UserId is not { } actor
            || !await permissions.HasPermissionAsync(actor, PermissionNames.EntityAwardsDecide, entityId, null, null, null, cancellationToken))
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT set_config('app.current_award_tender', {tenderId.ToString("D")}, true),
                   set_config('app.current_award_actor', {actor.ToString("D")}, true)
            """, cancellationToken);
        return actor;
    }

    private static AwardDecision Map(TenderAward award) =>
        new(award.ScoringRunId, new(award.BidId, award.SupplierNameEn, award.SupplierNameAr), award.Reason, award.AwardedAtUtc);

    private static AppException NotFound() => new(404, ErrorCodes.NotFound, "Resource was not found.");
}
