using EProcurement.Domain.Tenancy;

namespace EProcurement.Domain.Tenders;

public sealed class TenderTranslation : ITenantEntity
{
    public const int MaxTitleLength = 256;

    private TenderTranslation()
    {
    }

    internal TenderTranslation(Guid governmentEntityId, Guid tenderId, string language, string title, string description)
    {
        GovernmentEntityId = governmentEntityId;
        TenderId = tenderId;
        Language = language;
        SetContent(title, description);
    }

    public Guid GovernmentEntityId { get; private set; }
    public Guid TenderId { get; private set; }
    public string Language { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;

    internal static string NormalizeLanguage(string language)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(language);
        var normalized = language.Trim().ToLowerInvariant();
        return normalized is "ar" or "en"
            ? normalized
            : throw new ArgumentException("Tender translations support Arabic and English.", nameof(language));
    }

    internal void SetContent(string title, string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        var trimmedTitle = title.Trim();
        if (trimmedTitle.Length > MaxTitleLength)
        {
            throw new ArgumentOutOfRangeException(nameof(title), $"A title cannot exceed {MaxTitleLength} characters.");
        }

        Title = trimmedTitle;
        Description = description.Trim();
    }
}
