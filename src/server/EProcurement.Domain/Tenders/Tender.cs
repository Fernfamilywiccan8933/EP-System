using EProcurement.Domain.Tenancy;

namespace EProcurement.Domain.Tenders;

public sealed class Tender : ITenantEntity
{
    private readonly List<TenderTranslation> _translations = [];

    private Tender()
    {
    }

    public Tender(Guid governmentEntityId, DateTimeOffset createdAt, DateTimeOffset submissionDeadline)
    {
        if (governmentEntityId == Guid.Empty)
        {
            throw new ArgumentException("A tender must belong to a government entity.", nameof(governmentEntityId));
        }

        Id = Guid.NewGuid();
        GovernmentEntityId = governmentEntityId;
        CreatedAtUtc = createdAt.ToUniversalTime();
        SetSubmissionDeadline(submissionDeadline);
    }

    public Guid Id { get; private set; }
    public Guid GovernmentEntityId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset SubmissionDeadlineUtc { get; private set; }
    public DateTimeOffset? PublishedAtUtc { get; private set; }
    public TenderStatus Status { get; private set; } = TenderStatus.Draft;
    public string? RequirementsJson { get; private set; }
    public bool RequiresItemizedQuote { get; private set; }
    public byte[]? RequirementsPdf { get; private set; }
    public decimal? TechnicalWeight { get; private set; }
    public string? TechnicalChecklistJson { get; private set; }

    public bool TechnicalChecklistNeedsReview => TechnicalChecklistJson == "[]";

    public const decimal DefaultTechnicalWeight = 60m;

    public static bool IsValidTechnicalWeight(decimal weight) =>
        weight is >= 0m and <= 100m && decimal.Round(weight, 2) == weight;

    public void SetTechnicalWeight(decimal weight)
    {
        EnsureDraft();
        if (!IsValidTechnicalWeight(weight))
            throw new ArgumentOutOfRangeException(nameof(weight));
        TechnicalWeight = weight;
    }

    public void SetRequirements(bool requireItems, string? requirements, byte[]? pdf, bool removePdf)
    {
        EnsureDraft();
        RequiresItemizedQuote |= requireItems || requirements is not null;
        if (requirements is not null) RequirementsJson = requirements;
        if (removePdf)
        {
            RequirementsPdf = null;
            TechnicalChecklistJson = null;
        }
        else if (pdf is not null)
        {
            if (TechnicalChecklistJson is not null && (RequirementsPdf is null || !pdf.AsSpan().SequenceEqual(RequirementsPdf)))
                TechnicalChecklistJson = "[]";
            RequirementsPdf = pdf;
        }
    }

    public void ConfirmTechnicalChecklist(string checklist)
    {
        EnsureDraft();
        if (RequirementsPdf is null || string.IsNullOrWhiteSpace(checklist) || checklist == "[]")
            throw new InvalidOperationException("Confirmation requires a technical checklist and a requirements PDF.");
        TechnicalChecklistJson = checklist;
    }

    public IReadOnlyCollection<TenderTranslation> Translations => _translations.AsReadOnly();

    public void SetSubmissionDeadline(DateTimeOffset deadline)
    {
        EnsureDraft();
        if (deadline <= CreatedAtUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(deadline), "The deadline must be after draft creation.");
        }

        SubmissionDeadlineUtc = deadline.ToUniversalTime();
    }

    public void SetTranslation(string language, string title, string description)
    {
        EnsureDraft();
        language = TenderTranslation.NormalizeLanguage(language);

        var translation = _translations.Find(item => item.Language == language);
        if (translation is null)
        {
            _translations.Add(new TenderTranslation(GovernmentEntityId, Id, language, title, description));
            return;
        }

        translation.SetContent(title, description);
    }

    public void Publish(DateTimeOffset now)
    {
        EnsureDraft();
        if (now < CreatedAtUtc || now >= SubmissionDeadlineUtc)
        {
            throw new InvalidOperationException("Publication must fall between draft creation and the submission deadline.");
        }

        if (_translations.Count != 2)
        {
            throw new InvalidOperationException("Arabic and English translations are required to publish a tender.");
        }

        if (TechnicalChecklistNeedsReview)
            throw new InvalidOperationException("Review the technical checklist for the current PDF before publishing.");

        PublishedAtUtc = now.ToUniversalTime();
        Status = TenderStatus.Published;
    }

    public bool IsAcceptingBidsAt(DateTimeOffset now) =>
        Status == TenderStatus.Published && PublishedAtUtc is { } publishedAt &&
        now >= publishedAt && now < SubmissionDeadlineUtc;

    private void EnsureDraft()
    {
        if (Status != TenderStatus.Draft)
        {
            throw new InvalidOperationException("Only a draft tender can be changed or published.");
        }
    }
}
