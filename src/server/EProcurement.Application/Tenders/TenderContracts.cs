namespace EProcurement.Application.Tenders;

public sealed record TenderTranslationInput(string Language, string Title, string Description);

public sealed record TenderDraftRequest(
    DateTimeOffset? SubmissionDeadlineUtc,
    IReadOnlyList<TenderTranslationInput>? Translations);

public sealed record PublishTenderRequest(DateTimeOffset? SubmissionDeadlineUtc);

public sealed record TenderResponse(
    Guid Id,
    Guid GovernmentEntityId,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset SubmissionDeadlineUtc,
    DateTimeOffset? PublishedAtUtc,
    IReadOnlyList<TenderTranslationInput> Translations);

public interface ITenderService
{
    Task<TenderResponse> GetAsync(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken);

    Task<TenderResponse> CreateAsync(Guid governmentEntityId, TenderDraftRequest draft, CancellationToken cancellationToken);

    Task<TenderResponse> UpdateAsync(Guid governmentEntityId, Guid tenderId, TenderDraftRequest draft, CancellationToken cancellationToken);

    Task<TenderResponse> PublishAsync(Guid governmentEntityId, Guid tenderId, PublishTenderRequest? publication, CancellationToken cancellationToken);
}
