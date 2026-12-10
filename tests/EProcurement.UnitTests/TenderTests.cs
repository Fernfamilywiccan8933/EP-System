using EProcurement.Domain.Tenders;

namespace EProcurement.UnitTests;

public sealed class TenderTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(3));
    private static readonly DateTimeOffset Deadline = CreatedAt.AddHours(2);

    [Fact]
    public void DraftTranslationsReplaceByLanguageAndRequireSupportedLocales()
    {
        var tender = Draft();
        tender.SetTranslation(" EN ", "Original title", "English description");
        tender.SetTranslation("en", " Revised title ", "Updated description");

        var translation = Assert.Single(tender.Translations);
        Assert.Equal("en", translation.Language);
        Assert.Equal("Revised title", translation.Title);
        Assert.Throws<ArgumentException>(() => tender.SetTranslation("fr", "Title", "Description"));
        Assert.Throws<ArgumentException>(() => tender.SetTranslation("ar", " ", "Description"));
        Assert.Throws<InvalidOperationException>(() => tender.Publish(CreatedAt));
        Assert.Equal(TenderStatus.Draft, tender.Status);
    }

    [Fact]
    public void PublishedTenderUsesUtcAndClosesAtTheDeadline()
    {
        var tender = BilingualDraft();
        var publishedAt = CreatedAt.AddMinutes(10);
        Assert.False(tender.IsAcceptingBidsAt(publishedAt));

        tender.Publish(publishedAt);

        Assert.Equal(TenderStatus.Published, tender.Status);
        Assert.Equal(TimeSpan.Zero, tender.SubmissionDeadlineUtc.Offset);
        Assert.Equal(TimeSpan.Zero, tender.PublishedAtUtc!.Value.Offset);
        Assert.False(tender.IsAcceptingBidsAt(publishedAt.AddSeconds(-1)));
        Assert.True(tender.IsAcceptingBidsAt(publishedAt));
        Assert.True(tender.IsAcceptingBidsAt(Deadline.AddSeconds(-1)));
        Assert.False(tender.IsAcceptingBidsAt(Deadline));
        Assert.False(tender.IsAcceptingBidsAt(Deadline.AddSeconds(1)));
    }

    [Fact]
    public void DraftCannotPublishAtOrAfterTheDeadline()
    {
        var tender = BilingualDraft();

        Assert.Throws<InvalidOperationException>(() => tender.Publish(Deadline));
        Assert.Throws<InvalidOperationException>(() => tender.Publish(Deadline.AddSeconds(1)));
        Assert.Equal(TenderStatus.Draft, tender.Status);
        Assert.Null(tender.PublishedAtUtc);
    }

    [Fact]
    public void PublishedTenderCannotBeEditedOrPublishedAgain()
    {
        var tender = BilingualDraft();
        tender.Publish(CreatedAt);

        Assert.Throws<InvalidOperationException>(() => tender.SetSubmissionDeadline(Deadline.AddHours(2)));
        Assert.Throws<InvalidOperationException>(() => tender.SetTranslation("en", "New title", "New description"));
        Assert.Throws<InvalidOperationException>(() => tender.Publish(CreatedAt.AddSeconds(1)));
    }

    private static Tender Draft() => new(Guid.NewGuid(), CreatedAt, Deadline);

    private static Tender BilingualDraft()
    {
        var tender = Draft();
        tender.SetTranslation("en", "Tender", "English description");
        tender.SetTranslation("ar", "مناقصة", "وصف المناقصة");
        return tender;
    }
}
