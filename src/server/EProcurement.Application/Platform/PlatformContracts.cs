namespace EProcurement.Application.Platform;

public sealed record CreateGovernmentEntityRequest(string Code, string NameEn, string NameAr);

public sealed record UpdateGovernmentEntityRequest(string? NameEn, string? NameAr, string? Status);

public sealed record GovernmentEntityResponse(
    Guid Id,
    string Code,
    string NameEn,
    string NameAr,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);

public sealed record GovernmentEntityPage(IReadOnlyList<GovernmentEntityResponse> Items, bool HasNextPage);

public interface IPlatformEntityService
{
    Task<GovernmentEntityPage> ListAsync(int page, int pageSize, string? search, CancellationToken cancellationToken = default);

    Task<GovernmentEntityResponse> CreateAsync(CreateGovernmentEntityRequest request, CancellationToken cancellationToken = default);

    Task<GovernmentEntityResponse> UpdateAsync(Guid id, UpdateGovernmentEntityRequest request, CancellationToken cancellationToken = default);
}
