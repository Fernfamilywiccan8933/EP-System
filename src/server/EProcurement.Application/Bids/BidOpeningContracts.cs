using System.ComponentModel.DataAnnotations;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Bids;

namespace EProcurement.Application.Bids;

public sealed record AssignCommitteeMemberRequest([Required, EmailAddress, StringLength(254)] string Email, bool CanReviewTechnical, bool CanReviewFinancial);
public sealed record TenderCommitteeMemberResponse(Guid MembershipId, string Email, bool CanReviewTechnical, bool CanReviewFinancial);
public sealed record TechnicalOpeningResponse(DateTimeOffset? OpenedAtUtc);
public sealed record TechnicalBidResponse(Guid Id, DateTimeOffset SubmittedAtUtc, bool HasTechnicalDocument, TechnicalEvaluationResponse? Evaluation);
public sealed record AdvisoryEvidence(string Envelope, string Language, byte[] Document, string Requirements,
    IReadOnlyList<TechnicalRequirement>? TechnicalChecklist = null);

public interface IBidOpeningService
{
    Task<IReadOnlyList<TenderCommitteeMemberResponse>> ListCommitteeAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken);
    Task<TenderCommitteeMemberResponse> AssignAsync(Guid entityId, Guid tenderId, AssignCommitteeMemberRequest assignment, CancellationToken cancellationToken);
    Task RemoveAsync(Guid entityId, Guid tenderId, Guid membershipId, CancellationToken cancellationToken);
    Task<TechnicalOpeningResponse> GetOpeningAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken);
    Task<TechnicalOpeningResponse> OpenTechnicalAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken);
    Task<TenderPage<TechnicalBidResponse>> ListTechnicalAsync(Guid entityId, Guid tenderId, int page, CancellationToken cancellationToken);
    Task<BidDocumentDownload> DownloadTechnicalAsync(Guid entityId, Guid tenderId, Guid bidId, CancellationToken cancellationToken);
    Task<AdvisoryEvidence> PrepareAdvisoryAsync(Guid entityId, Guid tenderId, Guid bidId, BidEnvelope envelope,
        string language, CancellationToken cancellationToken);
}
