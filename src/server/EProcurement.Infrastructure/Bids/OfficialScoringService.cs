using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Domain.Bids;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Tenders;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Bids;

internal sealed class OfficialScoringService(ApplicationDbContext db, ITenantContext tenant, IRequestContext request,
    IUnitOfWork unitOfWork, IPermissionEvaluator permissions, IAuditService audit, TimeProvider clock) : IOfficialScoringService
{
    public async Task<OfficialScores?> GetAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        await AuthorizeAsync(entityId, tenderId, cancellationToken);
        if (!await db.Tenders.AnyAsync(tender => tender.Id == tenderId && tender.GovernmentEntityId == entityId, cancellationToken))
            throw NotFound();
        return await ReadAsync(entityId, tenderId, cancellationToken);
    }

    public async Task<OfficialScores> RunAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var actor = await AuthorizeAsync(entityId, tenderId, cancellationToken);
        var tender = await db.Tenders.FromSql($"""
            SELECT * FROM "Tenders" WHERE "GovernmentEntityId" = {entityId} AND "Id" = {tenderId} FOR UPDATE
            """).AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();

        var existing = await ReadAsync(entityId, tenderId, cancellationToken);
        if (existing is not null) return existing;

        var opening = await db.FinancialOpenings.AsNoTracking().SingleOrDefaultAsync(
            row => row.GovernmentEntityId == entityId && row.TenderId == tenderId, cancellationToken);
        if (tender.Status != TenderStatus.Published || opening is null) throw Incomplete();

        var technical = await db.TechnicalBidEvaluations.Where(row => row.GovernmentEntityId == entityId && row.TenderId == tenderId)
            .Select(row => new { row.BidId, row.Passed, row.QualityScore }).ToListAsync(cancellationToken);
        var financial = await db.FinancialBidEvaluations.Where(row => row.GovernmentEntityId == entityId && row.TenderId == tenderId)
            .ToDictionaryAsync(row => row.BidId, row => row.Price, cancellationToken);

        var passed = technical.Where(row => row.Passed).ToArray();
        if (passed.Length == 0 || passed.Any(row => row.QualityScore is null || !financial.ContainsKey(row.BidId)))
            throw Incomplete();

        var technicalWeight = tender.TechnicalWeight ??
            TenderService.ReadTechnicalWeight(null, TenderService.ReadRequirements(tender.RequirementsJson));
        var ranking = OfficialScoring.Rank(passed.Select(row =>
            new ScoringInput(row.BidId, row.QualityScore!.Value, financial[row.BidId])).ToArray(), technicalWeight);
        var now = clock.GetUtcNow();
        var run = new OfficialScores(Guid.NewGuid(), new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero),
            OfficialScoring.Algorithm, opening.Currency, technicalWeight, 100 - technicalWeight, ranking,
            technical.Where(row => !row.Passed).Select(row => row.BidId).Order().ToArray());

        db.OfficialScoringRuns.Add(new OfficialScoringRun
        {
            Id = run.Id, TenderId = tenderId, GovernmentEntityId = entityId,
            RunAtUtc = run.RunAtUtc, RunByUserId = actor, SnapshotJson = JsonSerializer.Serialize(run),
        });
        audit.Stage(new AuditEntry(AuditActions.Entity.OfficialScoringCompleted, nameof(Tender), tenderId.ToString("D"),
            actor, entityId, JsonSerializer.Serialize(new { run.Id, run.Algorithm, rankedBids = run.Ranking.Count }),
            request.IpAddress, request.CorrelationId));
        await db.SaveChangesAsync(cancellationToken);
        return run;
    }

    private async Task<OfficialScores?> ReadAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var json = await db.OfficialScoringRuns.Where(row => row.GovernmentEntityId == entityId && row.TenderId == tenderId)
            .Select(row => row.SnapshotJson).SingleOrDefaultAsync(cancellationToken);
        return json is null ? null : JsonSerializer.Deserialize<OfficialScores>(json);
    }

    private async Task<Guid> AuthorizeAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        unitOfWork.EnsureEntityTransaction();
        if (tenant.GovernmentEntityId != entityId || request.UserId is not { } actor
            || !await permissions.HasPermissionAsync(actor, PermissionNames.EntityScoringRunOfficial, entityId, null, null, null, cancellationToken))
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT set_config('app.current_scoring_tender', {tenderId.ToString("D")}, true),
                   set_config('app.current_scoring_actor', {actor.ToString("D")}, true)
            """, cancellationToken);
        return actor;
    }

    private static AppException Incomplete() =>
        new(409, "official_scoring_incomplete", "Open financial envelopes and confirm the price of every passing bid before scoring.");

    private static AppException NotFound() => new(404, ErrorCodes.NotFound, "Resource was not found.");
}
