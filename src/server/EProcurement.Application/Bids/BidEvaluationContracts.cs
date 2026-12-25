using System.ComponentModel.DataAnnotations;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Bids;

namespace EProcurement.Application.Bids;

public sealed record TechnicalEvaluationRequest(decimal? QualityScore, [StringLength(2000)] string? Notes);
public sealed record FinancialEvaluationRequest(decimal? Price, [StringLength(2000)] string? Notes);
public sealed record OpenFinancialRequest([RegularExpression("^[A-Za-z]{3}$")] string? Currency);
public sealed record TechnicalEvaluationResponse(bool Passed, decimal? QualityScore, string Notes);
public sealed record FinancialEvaluationResponse(decimal Price, string Notes);
public sealed record FinancialBidResponse(Guid Id, DateTimeOffset SubmittedAtUtc, bool HasFinancialDocument, FinancialEvaluationResponse? Evaluation, BidQuote? Quote = null);
public sealed record EvaluationWorkspaceResponse(DateTimeOffset? TechnicalOpenedAtUtc, DateTimeOffset? FinancialOpenedAtUtc, string? Currency,
    bool CanReviewTechnical, bool CanReviewFinancial, bool CanOpen, bool CanManageCommittee, string? TenderCurrency = null,
    bool FinancialReviewsLocked = false, int TechnicalPassingScore = TechnicalBidEvaluation.PassingScore);

public interface IBidEvaluationService
{
    Task<EvaluationWorkspaceResponse> GetWorkspaceAsync(Guid entityId, Guid tenderId, CancellationToken cancellationToken);
    Task<TechnicalEvaluationResponse> SaveTechnicalAsync(Guid entityId, Guid tenderId, Guid bidId, TechnicalEvaluationRequest request, CancellationToken cancellationToken);
    Task<EvaluationWorkspaceResponse> OpenFinancialAsync(Guid entityId, Guid tenderId, string? currency, CancellationToken cancellationToken);
    Task<TenderPage<FinancialBidResponse>> ListFinancialAsync(Guid entityId, Guid tenderId, int page, CancellationToken cancellationToken);
    Task<FinancialEvaluationResponse> SaveFinancialAsync(Guid entityId, Guid tenderId, Guid bidId, FinancialEvaluationRequest request, CancellationToken cancellationToken);
    Task<BidDocumentDownload> DownloadFinancialAsync(Guid entityId, Guid tenderId, Guid bidId, CancellationToken cancellationToken);
}
