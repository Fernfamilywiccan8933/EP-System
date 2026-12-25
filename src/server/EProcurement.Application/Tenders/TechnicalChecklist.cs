using System.Security.Cryptography;
using EProcurement.Application.Common;

namespace EProcurement.Application.Tenders;

public sealed record TechnicalRequirement(string Requirement, int? Page = null, string? Quote = null);

public sealed record ConfirmTechnicalChecklist(string? PdfVersion, IReadOnlyList<TechnicalRequirement> Entries)
{
    public const int MaximumEntries = 16;

    public static string Version(byte[] pdf) => Convert.ToHexStringLower(SHA256.HashData(pdf));

    public TechnicalRequirement[] Validate(byte[]? pdf, bool newPdf)
    {
        if (pdf is null || (!newPdf || PdfVersion is not null) && PdfVersion != Version(pdf))
            throw new AppException(409, "checklist_pdf_changed", "The requirements PDF changed. Review the current PDF and confirm its checklist.");

        if (Entries is not { Count: > 0 and <= MaximumEntries }
            || Entries.Any(entry => entry is null || string.IsNullOrWhiteSpace(entry.Requirement)
                || entry.Requirement.Length > 400 || entry.Quote?.Length > 240 || entry.Page is <= 0
                || (entry.Page is null) != string.IsNullOrWhiteSpace(entry.Quote)))
            throw new AppException(400, "checklist_invalid", "Enter one to sixteen technical requirements. Each cited source needs a page and quote.");

        return Entries.Select(entry => entry with { Requirement = entry.Requirement.Trim(), Quote = entry.Quote?.Trim() }).ToArray();
    }
}
