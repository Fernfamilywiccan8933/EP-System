using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Application.Tenders;

namespace EProcurement.UnitTests;

public sealed class OfficialScoringTests
{
    [Theory]
    [InlineData(40, 80)]
    [InlineData(50, 75)]
    [InlineData(60, 70)]
    [InlineData(70, 65)]
    [InlineData(25, 87.5)]
    [InlineData(0, 100)]
    [InlineData(100, 50)]
    public void Rank_UsesLowestEligiblePriceAndSelectedWeights(int technicalWeight, double expected)
    {
        var low = Guid.NewGuid();
        var high = Guid.NewGuid();
        var scores = OfficialScoring.Rank([new(low, 50, 10), new(high, 100, 20)], technicalWeight);
        Assert.Equal((decimal)expected, scores.Single(row => row.BidId == low).TotalScore);
        Assert.Equal(50m, scores.Single(row => row.BidId == high).PriceScore);
    }

    [Fact]
    public void Rank_PreservesTiesAndOrdersTiedRowsByBidId()
    {
        var higher = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var lower = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var last = Guid.NewGuid();
        var result = OfficialScoring.Rank([new(higher, 80, 20), new(last, 70, 30), new(lower, 80, 20)], 60);
        Assert.Equal(new[] { lower, higher, last }, result.Select(row => row.BidId));
        Assert.Equal(new[] { 1, 1, 3 }, result.Select(row => row.Rank));
        Assert.Equal(88m, result[0].TotalScore);
    }

    [Fact]
    public void Quote_RoundsEachLineAndRequiresEveryUnitPrice()
    {
        var item = new TenderItem("Item", "بند", 1.5m, "Box", "صندوق", null, null);
        var requirements = new TenderRequirements("USD", 60, [item, item]);
        var quote = BidPricing.Calculate(requirements, [0.03m, 0.01m]);
        Assert.Equal(new[] { 0.05m, 0.02m }, quote.Lines.Select(line => line.LineTotal));
        Assert.Equal(0.07m, quote.Total);
        Assert.Throws<RequestValidationException>(() => BidPricing.Calculate(requirements, [0.03m]));
        Assert.Throws<RequestValidationException>(() => BidPricing.Calculate(requirements, [0.03m, null]));
        Assert.Throws<RequestValidationException>(() => BidPricing.Calculate(requirements, [0.03m, 0.001m]));
    }
}
