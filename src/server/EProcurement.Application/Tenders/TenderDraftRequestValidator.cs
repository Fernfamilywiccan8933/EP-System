using EProcurement.Domain.Tenders;
using FluentValidation;

namespace EProcurement.Application.Tenders;

public sealed class TenderDraftRequestValidator : AbstractValidator<TenderDraftRequest>
{
    public TenderDraftRequestValidator()
    {
        RuleFor(request => request.Translations)
            .Cascade(CascadeMode.Stop)
            .Must(translations => translations is null or { Count: <= 2 })
            .WithMessage("A tender can have at most two translations.")
            .Must(translations => translations is null || translations
                .Select(translation => translation?.Language?.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase).Count() == translations.Count)
            .WithMessage("Each language may occur only once.");

        RuleForEach(request => request.Translations).NotNull().ChildRules(translation =>
        {
            translation.RuleFor(item => item.Language)
                .Cascade(CascadeMode.Stop)
                .NotEmpty()
                .Must(language => language.Trim().ToLowerInvariant() is "ar" or "en")
                .WithMessage("Use 'ar' or 'en' for the translation language.");
            translation.RuleFor(item => item.Title).NotEmpty()
                .Must(title => title is null || title.Trim().Length <= TenderTranslation.MaxTitleLength)
                .WithMessage($"The title cannot exceed {TenderTranslation.MaxTitleLength} characters.");
            translation.RuleFor(item => item.Description).NotEmpty();
        });
    }
}
