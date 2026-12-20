using EProcurement.Application.Common;
using EProcurement.Application.Tenders;

namespace EProcurement.Application.Bids;

public sealed record SubmitBidRequest(IReadOnlyList<decimal?>? UnitPrices);
public sealed record QuotedLine(decimal UnitPrice, decimal LineTotal);
public sealed record BidQuote(string Currency, IReadOnlyList<QuotedLine> Lines, decimal Total);

public static class BidPricing
{
    private const decimal MaximumTotal = 999999999999.99m;

    public static BidQuote Calculate(TenderRequirements requirements, IReadOnlyList<decimal?>? unitPrices)
    {
        if (unitPrices is null || unitPrices.Count != requirements.Items.Count
            || unitPrices.Any(price => price is null or <= 0 or > MaximumTotal || decimal.Round(price.Value, 2) != price))
            throw Invalid();

        var lines = requirements.Items.Select((item, index) =>
        {
            var price = unitPrices[index]!.Value;
            return new QuotedLine(price, decimal.Round(item.Quantity * price, 2, MidpointRounding.AwayFromZero));
        }).ToArray();
        var total = lines.Sum(line => line.LineTotal);
        if (total <= 0 || total > MaximumTotal) throw Invalid();

        return new BidQuote(requirements.Currency, lines, total);
    }

    private static RequestValidationException Invalid() => new(new Dictionary<string, string[]>
    {
        ["UnitPrices"] = ["Quote a positive unit price with up to two decimals for every item. The total must be within the allowed range."],
    });
}
