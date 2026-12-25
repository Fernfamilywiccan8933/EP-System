using EProcurement.Domain.Tenders;

namespace EProcurement.Application.Tenders;

public sealed record TenderTranslationInput(string Language, string Title, string Description);

public sealed record TenderTitle(string Language, string Title);

public sealed record TenderPage<T>(IReadOnlyList<T> Items, bool HasNextPage);

public sealed record TenderListItem(
    Guid Id, string Status, DateTimeOffset SubmissionDeadlineUtc, IReadOnlyList<TenderTitle> Titles);

public sealed record PublishedTenderListItem(
    Guid Id, string EntityNameEn, string EntityNameAr, DateTimeOffset SubmissionDeadlineUtc, IReadOnlyList<TenderTitle> Titles);

public sealed record TenderIssuer(Guid Id, string NameEn, string NameAr);

public enum SupplierTenderAvailability { All, Open, Closed }

public enum SupplierTenderSort { RecentlyPublished, ClosingSoonest }

public sealed record PublishedTenderFilter(
    Guid? IssuingEntityId, DateTimeOffset? ClosingFromUtc, DateTimeOffset? ClosingBeforeUtc,
    SupplierTenderAvailability Availability, SupplierTenderSort Sort);

public sealed record PublishedTenderResponse(
    Guid Id, string EntityNameEn, string EntityNameAr, DateTimeOffset SubmissionDeadlineUtc,
    DateTimeOffset PublishedAtUtc, IReadOnlyList<TenderTranslationInput> Translations,
    TenderRequirements? Requirements = null, bool HasRequirementsPdf = false, decimal TechnicalWeight = Tender.DefaultTechnicalWeight,
    IReadOnlyList<TechnicalRequirement>? TechnicalChecklist = null);

public sealed record TenderDraftRequest(
    DateTimeOffset? SubmissionDeadlineUtc,
    IReadOnlyList<TenderTranslationInput>? Translations, TenderRequirements? Requirements = null,
    bool RequireItemizedQuote = false, byte[]? RequirementsPdf = null, bool RemoveRequirementsPdf = false,
    decimal? TechnicalWeight = null, ConfirmTechnicalChecklist? ConfirmTechnicalChecklist = null);

public sealed record PublishTenderRequest(DateTimeOffset? SubmissionDeadlineUtc);

public sealed record TenderResponse(
    Guid Id,
    Guid GovernmentEntityId,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset SubmissionDeadlineUtc,
    DateTimeOffset? PublishedAtUtc,
    IReadOnlyList<TenderTranslationInput> Translations,
    bool CanEdit, TenderRequirements? Requirements = null, bool HasRequirementsPdf = false, bool RequiresItemizedQuote = false,
    decimal TechnicalWeight = Tender.DefaultTechnicalWeight, IReadOnlyList<TechnicalRequirement>? TechnicalChecklist = null,
    bool TechnicalChecklistNeedsReview = false, string? RequirementsPdfVersion = null);

public interface ITenderService
{
    Task<TenderPage<TenderListItem>> ListAsync(Guid governmentEntityId, int page, TenderStatus? status, CancellationToken cancellationToken);

    Task<TenderResponse> GetAsync(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken);
    Task<byte[]> GetRequirementsPdfAsync(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken);

    Task<TenderResponse> CreateAsync(Guid governmentEntityId, TenderDraftRequest draft, CancellationToken cancellationToken);

    Task<TenderResponse> UpdateAsync(Guid governmentEntityId, Guid tenderId, TenderDraftRequest draft, CancellationToken cancellationToken);

    Task<TenderResponse> PublishAsync(Guid governmentEntityId, Guid tenderId, PublishTenderRequest? publication, CancellationToken cancellationToken);
}

public interface IPublishedTenderService
{
    Task<TenderPage<PublishedTenderListItem>> ListAsync(
        Guid supplierId, int page, PublishedTenderFilter filter, CancellationToken cancellationToken);

    Task<IReadOnlyList<TenderIssuer>> ListIssuersAsync(Guid supplierId, CancellationToken cancellationToken);

    Task<PublishedTenderResponse> GetAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken);
    Task<byte[]> GetRequirementsPdfAsync(Guid supplierId, Guid tenderId, CancellationToken cancellationToken);
}
