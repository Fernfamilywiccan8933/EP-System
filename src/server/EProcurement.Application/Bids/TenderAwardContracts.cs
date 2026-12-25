using System.ComponentModel.DataAnnotations;
using EProcurement.Application.Tenders;

namespace EProcurement.Application.Bids;

public sealed record AwardRequest(Guid ScoringRunId, [Required, StringLength(2000)] string Reason);

public sealed record AwardCandidate(Guid BidId, string SupplierNameEn, string? SupplierNameAr);

public sealed record AwardDecision(Guid ScoringRunId, AwardCandidate Winner, string Reason, DateTimeOffset AwardedAtUtc);

public sealed record AwardWorkspace(OfficialScores? Run, AwardCandidate? Candidate, AwardDecision? Decision, bool ReviewerConflict = false);

public sealed record AwardNotification(Guid TenderId, string TenderTitleEn, string TenderTitleAr, DateTimeOffset AwardedAtUtc);

public interface ITenderAwardService
{
    Task<AwardWorkspace> GetAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken);
    Task<AwardDecision> AwardAsync(Guid entityId, Guid tenderId, AwardRequest decision, CancellationToken cancellationToken);
    Task<TenderPage<AwardNotification>> ListNotificationsAsync(Guid supplierId, int page, CancellationToken cancellationToken);
}
