using EProcurement.Application.Common;
using EProcurement.Domain.Tenders;

namespace EProcurement.Application.Tenders;

public sealed record TenderItem(string NameEn, string NameAr, decimal Quantity, string UnitEn, string UnitAr,
    string? DescriptionEn, string? DescriptionAr);

public sealed record TenderRequirements(string Currency, decimal TechnicalWeight, IReadOnlyList<TenderItem> Items)
{
    public const int MaximumPdfBytes = 5 * 1024 * 1024;

    public static bool ValidCurrency(string? code) =>
        code is { Length: 3 } && code.All(c => c is >= 'A' and <= 'Z');

    public TenderRequirements Validate()
    {
        var currency = Currency?.Trim().ToUpperInvariant();
        if (!Tender.IsValidTechnicalWeight(TechnicalWeight))
            throw Invalid("Enter a technical percentage from 0 to 100 with at most two decimal places.");
        if (!ValidCurrency(currency) || Items is not { Count: > 0 and <= 100 })
            throw Invalid("Set a three-letter currency code and 1 to 100 items.");

        if (Items.Any(item => item is null || !ValidText(item.NameEn, 200) || !ValidText(item.NameAr, 200)
            || !ValidText(item.UnitEn, 40) || !ValidText(item.UnitAr, 40) || item.DescriptionEn?.Length > 2000
            || item.DescriptionAr?.Length > 2000 || item.Quantity <= 0 || item.Quantity > 1000000000
            || decimal.Round(item.Quantity, 3) != item.Quantity))
            throw Invalid("Enter both item names and units, and a positive quantity with up to three decimal places for each item.");

        return this with
        {
            Currency = currency!,
            Items = Items.Select(item => item with { NameEn = item.NameEn.Trim(), NameAr = item.NameAr.Trim(),
                UnitEn = item.UnitEn.Trim(), UnitAr = item.UnitAr.Trim(),
                DescriptionEn = item.DescriptionEn?.Trim(), DescriptionAr = item.DescriptionAr?.Trim() }).ToArray(),
        };
    }

    public static RequestValidationException Invalid(string message) => new(new Dictionary<string, string[]>
    {
        ["Requirements"] = [message],
    });

    private static bool ValidText(string? text, int max) => !string.IsNullOrWhiteSpace(text) && text.Length <= max;
}
