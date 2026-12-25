using System.Text.Json;
using EProcurement.Application.Auditing;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenancy;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Membership;
using EProcurement.Domain.Rbac;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Auth;
using EProcurement.Infrastructure.Data;
using EProcurement.Infrastructure.Rbac;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Tenders;

public sealed class TenderService(
    ApplicationDbContext db,
    ITenantContext tenant,
    IUnitOfWork unitOfWork,
    IRequestContext request,
    IPermissionEvaluator permissions,
    IAuditService audit,
    IValidator<TenderDraftRequest> validator,
    TimeProvider clock) : ITenderService
{
    public async Task<TenderPage<TenderListItem>> ListAsync(
        Guid governmentEntityId, int page, TenderStatus? status, CancellationToken cancellationToken)
    {
        var actorId = RequireActor(governmentEntityId);
        var canPublish = await permissions.HasPermissionAsync(actorId, PermissionNames.EntityTendersPublish,
            governmentEntityId, null, null, null, cancellationToken);
        var assigned = EfPermissionAssignmentSource.QueryTenderPermissions(db, actorId, governmentEntityId)
            .Where(permission => permission.Name == PermissionNames.TenderViewInternal && permission.Scope == PermissionScope.Tender)
            .Select(permission => permission.TenderId);

        var canViewPublished = await CanViewPublishedAsync(actorId, governmentEntityId, cancellationToken);
        var committeeTenders = CommitteeTenders(actorId, governmentEntityId);
        var query = db.Tenders.AsNoTracking().Where(tender => tender.GovernmentEntityId == governmentEntityId
            && (canPublish || assigned.Contains(tender.Id)
                || (tender.Status == TenderStatus.Published && (canViewPublished || committeeTenders.Contains(tender.Id)))));
        if (status is { } selectedStatus)
        {
            query = query.Where(tender => tender.Status == selectedStatus);
        }

        var rows = await query
            .OrderByDescending(tender => tender.CreatedAtUtc).ThenBy(tender => tender.Id)
            .Skip(TenderPagination.Offset(page)).Take(TenderPagination.PageSize + 1)
            .Select(tender => new TenderListItem(tender.Id, tender.Status.ToString(), tender.SubmissionDeadlineUtc,
                tender.Translations.OrderBy(item => item.Language).Select(item => new TenderTitle(item.Language, item.Title)).ToArray()))
            .ToListAsync(cancellationToken);
        return TenderPagination.ToPage(rows);
    }

    public async Task<TenderResponse> GetAsync(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken)
    {
        var actorId = RequireActor(governmentEntityId);
        if (!await permissions.HasPermissionAsync(actorId, PermissionNames.TenderViewInternal,
                governmentEntityId, null, tenderId, null, cancellationToken)
            && !await permissions.HasPermissionAsync(actorId, PermissionNames.EntityTendersPublish,
                governmentEntityId, null, null, null, cancellationToken))
        {
            var canViewPublished = await CanViewPublishedAsync(actorId, governmentEntityId, cancellationToken);
            var committee = CommitteeTenders(actorId, governmentEntityId);
            if (!await db.Tenders.AnyAsync(item => item.Id == tenderId && item.GovernmentEntityId == governmentEntityId
                    && item.Status == TenderStatus.Published && (canViewPublished || committee.Contains(item.Id)), cancellationToken))
                throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        }

        var tender = await db.Tenders.AsNoTracking().Include(item => item.Translations)
            .SingleOrDefaultAsync(item => item.Id == tenderId && item.GovernmentEntityId == governmentEntityId, cancellationToken)
            ?? throw NotFound();
        var canEdit = tender.Status == TenderStatus.Draft && await permissions.HasPermissionAsync(actorId,
            PermissionNames.EntityTendersCreate, governmentEntityId, null, null, null, cancellationToken)
            && await permissions.HasPermissionAsync(actorId,
            PermissionNames.TenderUpdate, governmentEntityId, null, tenderId, null, cancellationToken);
        return Map(tender, canEdit);
    }

    public async Task<TenderResponse> CreateAsync(Guid governmentEntityId, TenderDraftRequest draft, CancellationToken cancellationToken)
    {
        var actorId = RequireActor(governmentEntityId);
        await AuthService.EnsureValidAsync(validator, draft, cancellationToken);

        var now = ToDatabaseTimestamp(clock.GetUtcNow());
        var deadline = RequireFutureDeadline(draft.SubmissionDeadlineUtc, now);

        if (draft.Translations is not { Count: > 0 })
        {
            throw InvalidField(nameof(draft.Translations), "Add at least one translation to create a draft.");
        }

        var membershipId = await db.EntityMemberships
            .Where(membership => membership.UserId == actorId && membership.GovernmentEntityId == governmentEntityId
                && membership.Status == MembershipStatus.Active)
            .Select(membership => (Guid?)membership.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (membershipId is not { } activeMembershipId)
        {
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        }

        var tender = new Tender(governmentEntityId, now, deadline);
        ApplyTranslations(tender, draft.Translations);
        ApplyRequirements(tender, draft);
        db.Tenders.Add(tender);
        db.TenderRoleAssignments.Add(new TenderRoleAssignment
        {
            GovernmentEntityId = governmentEntityId,
            TenderId = tender.Id,
            EntityMembershipId = activeMembershipId,
            RoleDefinitionId = RbacCatalog.GetRole(RoleNames.ProcurementOfficer).Id,
        });
        await SaveAsync(tender, actorId, AuditActions.Entity.TenderCreated, cancellationToken);
        return Map(tender, canEdit: true);
    }

    public async Task<TenderResponse> UpdateAsync(
        Guid governmentEntityId, Guid tenderId, TenderDraftRequest draft, CancellationToken cancellationToken)
    {
        var actorId = RequireActor(governmentEntityId);
        if (!await permissions.HasPermissionAsync(actorId, PermissionNames.EntityTendersCreate, governmentEntityId, null, null, null, cancellationToken))
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        await AuthService.EnsureValidAsync(validator, draft, cancellationToken);
        if (draft.SubmissionDeadlineUtc is null && draft.Translations is not { Count: > 0 }
            && draft.Requirements is null && draft.RequirementsPdf is null && !draft.RemoveRequirementsPdf
            && !draft.RequireItemizedQuote && draft.TechnicalWeight is null && draft.ConfirmTechnicalChecklist is null)
        {
            throw InvalidField(nameof(draft.Translations), "Provide a translation or a new submission deadline.");
        }

        var tender = await LockDraftAsync(governmentEntityId, tenderId, cancellationToken);
        if (draft.SubmissionDeadlineUtc is { } deadline)
        {
            var now = ToDatabaseTimestamp(clock.GetUtcNow());
            var earliest = now > tender.CreatedAtUtc ? now : tender.CreatedAtUtc;
            tender.SetSubmissionDeadline(RequireFutureDeadline(deadline, earliest));
        }

        ApplyTranslations(tender, draft.Translations);
        ApplyRequirements(tender, draft);
        await SaveAsync(tender, actorId, AuditActions.Entity.TenderUpdated, cancellationToken);
        return Map(tender, canEdit: true);
    }

    public async Task<TenderResponse> PublishAsync(
        Guid governmentEntityId, Guid tenderId, PublishTenderRequest? publication, CancellationToken cancellationToken)
    {
        var actorId = RequireActor(governmentEntityId);
        var tender = await LockDraftAsync(governmentEntityId, tenderId, cancellationToken);
        var now = ToDatabaseTimestamp(clock.GetUtcNow());
        var deadline = publication?.SubmissionDeadlineUtc is { } replacement
            ? RequireFutureDeadline(replacement, now)
            : tender.SubmissionDeadlineUtc;
        if (now < tender.CreatedAtUtc || now >= deadline)
        {
            throw new AppException(409, ErrorCodes.TenderDeadlinePassed, "Publish the tender before its submission deadline.");
        }

        if (tender.Translations.Count != 2)
        {
            throw new AppException(409, ErrorCodes.TenderTranslationsRequired, "Add Arabic and English translations before publishing.");
        }

        if (tender.RequiresItemizedQuote && tender.RequirementsJson is null)
            throw TenderRequirements.Invalid("Add tender items and a currency before publishing.");

        if (tender.TechnicalChecklistNeedsReview)
            throw new AppException(409, "checklist_pdf_changed", "Review the technical checklist for the current PDF before publishing.");

        if (deadline != tender.SubmissionDeadlineUtc)
        {
            tender.SetSubmissionDeadline(deadline);
        }

        tender.Publish(now);
        await SaveAsync(tender, actorId, AuditActions.Entity.TenderPublished, cancellationToken);
        return Map(tender, canEdit: false);
    }

    public async Task<byte[]> GetRequirementsPdfAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken)
    {
        await GetAsync(entityId, tenderId, cancellationToken);
        return await db.Tenders.Where(tender => tender.GovernmentEntityId == entityId && tender.Id == tenderId)
            .Select(tender => tender.RequirementsPdf).SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
    }

    private static void ApplyRequirements(Tender tender, TenderDraftRequest draft)
    {
        var pdf = draft.RequirementsPdf;
        if (pdf is not null && (pdf.Length > TenderRequirements.MaximumPdfBytes || !pdf.AsSpan().StartsWith("%PDF-"u8)
                || draft.RemoveRequirementsPdf))
            throw TenderRequirements.Invalid("Upload a PDF no larger than 5 MiB or remove the current PDF.");

        var requirements = draft.Requirements?.Validate();
        if (draft.TechnicalWeight is { } weight && !Tender.IsValidTechnicalWeight(weight))
            throw InvalidField(nameof(draft.TechnicalWeight), "Enter a technical percentage from 0 to 100 with at most two decimal places.");
        if ((draft.TechnicalWeight ?? requirements?.TechnicalWeight) is { } selectedWeight)
            tender.SetTechnicalWeight(selectedWeight);
        tender.SetRequirements(draft.RequireItemizedQuote, requirements is null ? null : JsonSerializer.Serialize(requirements),
            pdf, draft.RemoveRequirementsPdf);
        if (draft.ConfirmTechnicalChecklist is { } confirmation)
            tender.ConfirmTechnicalChecklist(JsonSerializer.Serialize(confirmation.Validate(tender.RequirementsPdf, pdf is not null)));
    }

    internal static TenderRequirements? ReadRequirements(string? json) =>
        json is null ? null : JsonSerializer.Deserialize<TenderRequirements>(json);

    internal static IReadOnlyList<TechnicalRequirement>? ReadTechnicalChecklist(string? json) =>
        json is null or "[]" ? null : JsonSerializer.Deserialize<TechnicalRequirement[]>(json);

    internal static decimal ReadTechnicalWeight(decimal? technicalWeight, TenderRequirements? requirements) =>
        technicalWeight ?? requirements?.TechnicalWeight ?? Tender.DefaultTechnicalWeight;

    internal static TenderRequirements? WithTechnicalWeight(TenderRequirements? requirements, decimal technicalWeight) =>
        requirements is null ? null : requirements with { TechnicalWeight = technicalWeight };

    private IQueryable<Guid> CommitteeTenders(Guid actorId, Guid entityId) =>
        from member in db.TenderCommitteeMembers
        join membership in db.EntityMemberships on member.EntityMembershipId equals membership.Id
        where member.GovernmentEntityId == entityId && membership.UserId == actorId
            && membership.Status == MembershipStatus.Active
        select member.TenderId;

    private async Task<bool> CanViewPublishedAsync(Guid actorId, Guid entityId, CancellationToken cancellationToken) =>
        await permissions.HasPermissionAsync(actorId, PermissionNames.EntityBidsOpen, entityId, null, null, null, cancellationToken)
        || await permissions.HasPermissionAsync(actorId, PermissionNames.EntityTendersManageCommittee, entityId, null, null, null, cancellationToken)
        || await permissions.HasPermissionAsync(actorId, PermissionNames.EntityScoringRunOfficial, entityId, null, null, null, cancellationToken)
        || await permissions.HasPermissionAsync(actorId, PermissionNames.EntityAwardsDecide, entityId, null, null, null, cancellationToken);

    private Guid RequireActor(Guid governmentEntityId)
    {
        unitOfWork.EnsureEntityTransaction();
        return tenant.GovernmentEntityId == governmentEntityId && request.UserId is { } actorId
            ? actorId
            : throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
    }

    private async Task<Tender> LockDraftAsync(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken)
    {
        // Serialize edits and publication. Load translations after acquiring the parent lock so they reflect the latest edit.
        var tender = await db.Tenders.FromSql($"""
            SELECT * FROM "Tenders"
            WHERE "GovernmentEntityId" = {governmentEntityId} AND "Id" = {tenderId}
            FOR UPDATE
            """).SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
        if (tender.Status != TenderStatus.Draft)
        {
            throw new AppException(409, ErrorCodes.TenderNotDraft, "Only a draft tender can be edited or published.");
        }

        await db.Entry(tender).Collection(item => item.Translations).LoadAsync(cancellationToken);
        return tender;
    }

    private async Task SaveAsync(Tender tender, Guid actorId, string action, CancellationToken cancellationToken)
    {
        audit.Stage(new AuditEntry(action, nameof(Tender), tender.Id.ToString("D"), actorId,
            tender.GovernmentEntityId, null, request.IpAddress, request.CorrelationId));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void ApplyTranslations(Tender tender, IReadOnlyList<TenderTranslationInput>? translations)
    {
        foreach (var translation in translations ?? [])
        {
            tender.SetTranslation(translation.Language, translation.Title, translation.Description);
        }
    }

    private static TenderResponse Map(Tender tender, bool canEdit)
    {
        var requirements = ReadRequirements(tender.RequirementsJson);
        var weight = ReadTechnicalWeight(tender.TechnicalWeight, requirements);
        return new TenderResponse(
            tender.Id, tender.GovernmentEntityId, tender.Status.ToString(), tender.CreatedAtUtc, tender.SubmissionDeadlineUtc,
            tender.PublishedAtUtc, tender.Translations.OrderBy(item => item.Language, StringComparer.Ordinal)
                .Select(item => new TenderTranslationInput(item.Language, item.Title, item.Description)).ToArray(), canEdit,
            WithTechnicalWeight(requirements, weight), tender.RequirementsPdf is not null, tender.RequiresItemizedQuote, weight,
            ReadTechnicalChecklist(tender.TechnicalChecklistJson), tender.TechnicalChecklistNeedsReview,
            canEdit && tender.RequirementsPdf is { } pdf ? ConfirmTechnicalChecklist.Version(pdf) : null);
    }

    private static AppException NotFound() => new(404, ErrorCodes.NotFound, "Resource was not found.");

    private static DateTimeOffset RequireFutureDeadline(DateTimeOffset? deadline, DateTimeOffset earliest)
    {
        DateTimeOffset? normalized = deadline is { } value ? ToDatabaseTimestamp(value) : null;
        if (normalized is not { } future || future <= earliest)
        {
            throw InvalidField(nameof(TenderDraftRequest.SubmissionDeadlineUtc), "Set a submission deadline in the future.");
        }

        return future;
    }

    private static DateTimeOffset ToDatabaseTimestamp(DateTimeOffset value) =>
        new(value.UtcTicks - value.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);

    private static RequestValidationException InvalidField(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
