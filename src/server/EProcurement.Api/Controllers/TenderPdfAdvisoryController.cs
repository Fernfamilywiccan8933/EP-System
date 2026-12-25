using System.Globalization;
using EProcurement.Api.Errors;
using EProcurement.Application.Common;
using EProcurement.Application.Rbac;
using EProcurement.Application.Tenders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.EntityTendersCreate)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/entities/{governmentEntityId:guid}/tenders")]
public sealed class TenderPdfAdvisoryController(LocalAdvisoryClient advisory) : ControllerBase
{
    [HttpPost("technical-checklist/extract")]
    [RequestSizeLimit(7_100_000)]
    public async Task<ActionResult<ChecklistExtraction>> Extract(ExtractRequest request, CancellationToken cancellationToken)
    {
        var pdf = RequirePdf(request);
        var language = ErrorLocalizer.IsArabic(Request.Headers.AcceptLanguage.ToString()) ? "ar" : "en";
        var result = await advisory.RequestAsync<LocalExtraction>("extract-requirements", new { document = pdf, language }, cancellationToken);
        if (!LocalAdvisoryClient.ValidText(result.Model, 200) || result.PageCount < 1 || result.PagesRead < 1
            || result.PagesRead > result.PageCount || result.Suggestions is not { Length: <= ConfirmTechnicalChecklist.MaximumEntries }
            || result.Suggestions.Any(item => item is null || item.Page < 1 || item.Page > result.PageCount
                || !LocalAdvisoryClient.ValidText(item.Requirement, 400) || !LocalAdvisoryClient.ValidText(item.Quote, 240)
                || !LocalAdvisoryClient.ValidText(item.Reason, 240)))
            throw LocalAdvisoryClient.Unavailable();

        return Ok(new ChecklistExtraction(ConfirmTechnicalChecklist.Version(pdf), result.Model, result.PagesRead,
            result.PageCount, result.Partial, result.Suggestions));
    }

    [HttpPost("items/extract")]
    [RequestSizeLimit(7_100_000)]
    public async Task<ActionResult<ItemExtraction>> ExtractItems(ExtractRequest request, CancellationToken cancellationToken)
    {
        var pdf = RequirePdf(request);
        var language = ErrorLocalizer.IsArabic(Request.Headers.AcceptLanguage.ToString()) ? "ar" : "en";
        var result = await advisory.RequestAsync<ItemExtraction>("extract-items", new { document = pdf, language }, cancellationToken);
        if (!LocalAdvisoryClient.ValidText(result.Model, 200) || result.PageCount < 1 || result.PagesRead < 1
            || result.PagesRead > result.PageCount || result.Suggestions is not { Length: <= 16 }
            || result.Suggestions.Any(item => item is null || item.Page < 1 || item.Page > result.PageCount
                || !LocalAdvisoryClient.ValidText(item.Quote, 400) || !LocalAdvisoryClient.ValidText(item.Reason, 240)
                || (item.NameEn is null && item.NameAr is null) || !OptionalText(item.NameEn, 200) || !OptionalText(item.NameAr, 200)
                || !OptionalText(item.UnitEn, 40) || !OptionalText(item.UnitAr, 40)
                || !OptionalText(item.DescriptionEn, 240) || !OptionalText(item.DescriptionAr, 240)
                || !ValidQuantity(item.Quantity)))
            throw LocalAdvisoryClient.Unavailable();

        return Ok(result);
    }

    private static byte[] RequirePdf(ExtractRequest request)
    {
        if (request.Document is not { Length: > 0 and <= TenderRequirements.MaximumPdfBytes } pdf
            || !pdf.AsSpan().StartsWith("%PDF-"u8))
            throw new AppException(400, "checklist_invalid_pdf", "Upload a PDF no larger than 5 MiB.");
        return pdf;
    }

    private static bool OptionalText(string? text, int maximum) => text is null || LocalAdvisoryClient.ValidText(text, maximum);

    private static bool ValidQuantity(string? quantity) =>
        quantity is null || (quantity.Length <= 14
            && decimal.TryParse(quantity, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            && value is > 0 and <= 1_000_000_000 && decimal.Round(value, 3) == value);

    public sealed record ExtractRequest(byte[]? Document);
    public sealed record Suggestion(string Requirement, int Page, string Quote, string Reason);
    public sealed record LocalExtraction(string Model, int PagesRead, int PageCount, bool Partial, Suggestion[] Suggestions);
    public sealed record ChecklistExtraction(string PdfVersion, string Model, int PagesRead, int PageCount, bool Partial, Suggestion[] Suggestions);
    public sealed record ItemExtraction(string Model, int PagesRead, int PageCount, bool Partial, SuggestedItem[] Suggestions);
    public sealed record SuggestedItem(string? NameEn, string? NameAr, string? Quantity, string? UnitEn, string? UnitAr,
        string? DescriptionEn, string? DescriptionAr, int Page, string Quote, string Reason);
}
