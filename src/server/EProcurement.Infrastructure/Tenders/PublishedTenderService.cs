using EProcurement.Application.Common;
using EProcurement.Application.Tenancy;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Tenancy;
using EProcurement.Domain.Tenders;
using EProcurement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace EProcurement.Infrastructure.Tenders;

public sealed class PublishedTenderService(
    ApplicationDbContext db, ITenantContext tenant, IUnitOfWork unitOfWork, TimeProvider clock) : IPublishedTenderService
{
    public async Task<TenderPage<PublishedTenderListItem>> ListAsync(
        Guid supplierId, int page, PublishedTenderFilter filter, CancellationToken cancellationToken)
    {
        var query = EligibleTenders(supplierId);
        if (filter.IssuingEntityId is { } entityId)
        {
            query = query.Where(item => item.Tender.GovernmentEntityId == entityId);
        }

        if (filter.ClosingFromUtc?.ToUniversalTime() is { } from)
        {
            query = query.Where(item => item.Tender.SubmissionDeadlineUtc >= from);
        }

        if (filter.ClosingBeforeUtc?.ToUniversalTime() is { } before)
        {
            query = query.Where(item => item.Tender.SubmissionDeadlineUtc < before);
        }

        var now = clock.GetUtcNow();
        query = filter.Availability switch
        {
            SupplierTenderAvailability.Open => query.Where(item => item.Tender.SubmissionDeadlineUtc > now),
            SupplierTenderAvailability.Closed => query.Where(item => item.Tender.SubmissionDeadlineUtc <= now),
            _ => query,
        };

        var ordered = filter.Sort == SupplierTenderSort.ClosingSoonest
            ? query.OrderBy(item => item.Tender.SubmissionDeadlineUtc).ThenBy(item => item.Tender.Id)
            : query.OrderByDescending(item => item.Tender.PublishedAtUtc).ThenBy(item => item.Tender.Id);
        var rows = await ordered
            .Skip(TenderPagination.Offset(page)).Take(TenderPagination.PageSize + 1)
            .Select(item => new PublishedTenderListItem(item.Tender.Id, item.Entity.NameEn, item.Entity.NameAr,
                item.Tender.SubmissionDeadlineUtc, item.Tender.Translations.OrderBy(translation => translation.Language)
                    .Select(translation => new TenderTitle(translation.Language, translation.Title)).ToArray()))
            .ToListAsync(cancellationToken);
        return TenderPagination.ToPage(rows);
    }

    public async Task<IReadOnlyList<TenderIssuer>> ListIssuersAsync(Guid supplierId, CancellationToken cancellationToken) =>
        await EligibleTenders(supplierId)
            .Select(item => new TenderIssuer(item.Entity.Id, item.Entity.NameEn, item.Entity.NameAr))
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<PublishedTenderResponse> GetAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken)
    {
        var row = await EligibleTenders(supplierId).Where(item => item.Tender.Id == tenderId)
            .Select(item => new
            {
                item.Tender.Id, item.Entity.NameEn, item.Entity.NameAr, item.Tender.SubmissionDeadlineUtc,
                item.Tender.PublishedAtUtc, item.Tender.RequirementsJson, item.Tender.TechnicalWeight, HasPdf = item.Tender.RequirementsPdf != null,
                item.Tender.TechnicalChecklistJson,
                Translations = item.Tender.Translations.OrderBy(translation => translation.Language)
                    .Select(translation => new TenderTranslationInput(translation.Language, translation.Title, translation.Description)).ToArray(),
            })
            .SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();
        var requirements = TenderService.ReadRequirements(row.RequirementsJson);
        var weight = TenderService.ReadTechnicalWeight(row.TechnicalWeight, requirements);
        return new PublishedTenderResponse(row.Id, row.NameEn, row.NameAr, row.SubmissionDeadlineUtc, row.PublishedAtUtc!.Value,
            row.Translations, TenderService.WithTechnicalWeight(requirements, weight), row.HasPdf, weight,
            TenderService.ReadTechnicalChecklist(row.TechnicalChecklistJson));
    }

    public async Task<byte[]> GetRequirementsPdfAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken) =>
        await EligibleTenders(supplierId).Where(item => item.Tender.Id == tenderId).Select(item => item.Tender.RequirementsPdf)
            .SingleOrDefaultAsync(cancellationToken) ?? throw NotFound();

    private static AppException NotFound() => new(404, ErrorCodes.NotFound, "Resource was not found.");

    private IQueryable<EligibleTender> EligibleTenders(Guid supplierId)
    {
        unitOfWork.EnsureSupplierTransaction();
        if (tenant.SupplierOrganizationId != supplierId)
        {
            throw new AppException(403, ErrorCodes.AccessDenied, "Access denied.");
        }

        return EligibleTenders(db, supplierId, clock.GetUtcNow());
    }

    internal static IQueryable<EligibleTender> EligibleTenders(ApplicationDbContext db, Guid supplierId, DateTimeOffset now)
    {
        // Supplier browsing uses a separate scope. PostgreSQL independently enforces the same publication and eligibility rules.
        return from tender in db.Tenders.IgnoreQueryFilters().AsNoTracking()
               join entity in db.GovernmentEntities on tender.GovernmentEntityId equals entity.Id
               where tender.Status == TenderStatus.Published && entity.Status == GovernmentEntityStatus.Active
                   && db.EntitySupplierRegistrations.Any(registration => registration.GovernmentEntityId == entity.Id
                       && registration.SupplierId == supplierId && registration.IsActive
                       && (registration.ValidUntilUtc == null || registration.ValidUntilUtc > now))
               select new EligibleTender { Tender = tender, Entity = entity };
    }

    internal sealed class EligibleTender
    {
        public required Tender Tender { get; init; }
        public required GovernmentEntity Entity { get; init; }
    }
}
