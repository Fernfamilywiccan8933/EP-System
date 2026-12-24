using EProcurement.Domain.Tenders;

namespace EProcurement.Application.Bids;

public sealed record ScoringInput(Guid BidId, decimal TechnicalScore, decimal Price);
public sealed record RankedBid(Guid BidId, int Rank, decimal TechnicalScore, decimal Price, decimal PriceScore,
    decimal WeightedTechnical, decimal WeightedPrice, decimal TotalScore);
public sealed record OfficialScores(Guid Id, DateTimeOffset RunAtUtc, string Algorithm, string Currency,
    decimal TechnicalWeight, decimal PriceWeight, IReadOnlyList<RankedBid> Ranking, IReadOnlyList<Guid> ExcludedBids);

public static class OfficialScoring
{
    public const string Algorithm = "lowest-price-weighted-v1";

    public static IReadOnlyList<RankedBid> Rank(IReadOnlyList<ScoringInput> inputs, decimal technicalWeight)
    {
        if (!Tender.IsValidTechnicalWeight(technicalWeight) || inputs.Count == 0
            || inputs.Any(input => input.Price <= 0 || input.TechnicalScore is < 0 or > 100))
            throw new ArgumentException("Scoring requires passing bids, positive prices and a supported weight.");

        var lowest = inputs.Min(input => input.Price);
        var scores = inputs.Select(input =>
        {
            var priceScore = 100m * lowest / input.Price;
            var weightedTechnical = input.TechnicalScore * technicalWeight / 100m;
            var weightedPrice = priceScore * (100 - technicalWeight) / 100m;
            return new RankedBid(input.BidId, 0, input.TechnicalScore, input.Price, Round(priceScore),
                Round(weightedTechnical), Round(weightedPrice), Round(weightedTechnical + weightedPrice));
        }).OrderByDescending(item => item.TotalScore).ThenBy(item => item.BidId).ToArray();

        var rank = 1;
        for (var index = 0; index < scores.Length; index++)
        {
            if (index > 0 && scores[index].TotalScore != scores[index - 1].TotalScore) rank = index + 1;
            scores[index] = scores[index] with { Rank = rank };
        }

        return scores;
    }

    private static decimal Round(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);
}

public interface IOfficialScoringService
{
    Task<OfficialScores?> GetAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken);
    Task<OfficialScores> RunAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken);
}
