using EProcurement.Api.Errors;
using EProcurement.Application.Bids;
using EProcurement.Application.Common;
using EProcurement.Application.Tenders;
using EProcurement.Domain.Bids;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/entities/{governmentEntityId:guid}/tenders/{tenderId:guid}/opening/{envelope}/bids/{bidId:guid}/advisory")]
public sealed class BidAdvisoryController(IBidOpeningService opening, LocalAdvisoryClient advisory) : ControllerBase
{
    public const string ClientName = "BidAdvisory";

    [HttpPost]
    public async Task<ActionResult<AdvisoryResult>> Analyze(Guid governmentEntityId, Guid tenderId, Guid bidId, string envelope,
        CancellationToken cancellationToken)
    {
        var type = envelope switch
        {
            "technical" => BidEnvelope.Technical,
            "financial" => BidEnvelope.Financial,
            _ => throw new AppException(404, ErrorCodes.NotFound, "Resource was not found."),
        };
        var language = ErrorLocalizer.IsArabic(Request.Headers.AcceptLanguage.ToString()) ? "ar" : "en";
        // Apply the envelope release and reviewer assignment checks before sending evidence to AI.
        var evidence = await opening.PrepareAdvisoryAsync(governmentEntityId, tenderId, bidId, type, language, cancellationToken);
        if (evidence.TechnicalChecklist is { Count: > 0 } checklist)
            return Ok(await CompareAsync(evidence, checklist, cancellationToken));

        var result = await advisory.RequestAsync<AdvisoryResult>("analyze",
            new { evidence.Envelope, evidence.Language, evidence.Document, evidence.Requirements }, cancellationToken);
        if (!LocalAdvisoryClient.ValidText(result.Model, 200) || !LocalAdvisoryClient.ValidText(result.Summary, 1200)
            || result.ReviewPoints is not { Length: > 0 and <= 5 }
            || result.ReviewPoints.Any(point => !LocalAdvisoryClient.ValidText(point, 500)))
            throw LocalAdvisoryClient.Unavailable();
        return Ok(result);
    }

    private async Task<AdvisoryResult> CompareAsync(AdvisoryEvidence evidence, IReadOnlyList<TechnicalRequirement> checklist,
        CancellationToken cancellationToken)
    {
        var result = await advisory.RequestAsync<ComparisonResponse>("compare-technical", new ComparisonRequest(
            evidence.Language, evidence.Document, checklist.Select(entry => entry.Requirement).ToArray()), cancellationToken);
        if (!LocalAdvisoryClient.ValidText(result.Model, 200) || result.PagesRead < 0
            || result.PageCount is <= 0 || result.PagesRead > (result.PageCount ?? 0)
            || result.Findings is null || result.Findings.Length != checklist.Count)
            throw LocalAdvisoryClient.Unavailable();

        var findings = new TechnicalFinding[checklist.Count];
        for (var index = 0; index < findings.Length; index++)
        {
            var finding = result.Findings[index];
            if (finding is null || finding.Number != index + 1 || !LocalAdvisoryClient.ValidText(finding.Reason, 360))
                throw LocalAdvisoryClient.Unavailable();
            var cited = result.PagesRead > 0 && finding.Page is > 0
                && finding.Page <= result.PageCount && LocalAdvisoryClient.ValidText(finding.Quote, 240);
            var uncited = finding.Page is null && finding.Quote is null;
            var valid = finding.Status switch
            {
                "evidence_found" or "possible_mismatch" => cited,
                "not_found" => uncited,
                "needs_review" => cited || uncited,
                _ => false,
            };
            if (!valid) throw LocalAdvisoryClient.Unavailable();
            findings[index] = new TechnicalFinding(checklist[index], finding);
        }

        return new AdvisoryResult(result.Model, null, [], new(result.PagesRead, result.PageCount, result.Partial, findings));
    }

    public sealed record AdvisoryResult(string Model, string? Summary, string[] ReviewPoints, TechnicalComparison? Comparison = null);
    public sealed record TechnicalComparison(int PagesRead, int? PageCount, bool Partial, TechnicalFinding[] Findings);
    public sealed record TechnicalFinding(TechnicalRequirement Requirement, BidFinding Finding);
    public sealed record BidFinding(int Number, string Status, string Reason, int? Page, string? Quote);
    public sealed record ComparisonRequest(string Language, byte[] Document, string[] Requirements);
    public sealed record ComparisonResponse(string Model, int PagesRead, int? PageCount, bool Partial, BidFinding[] Findings);
}
