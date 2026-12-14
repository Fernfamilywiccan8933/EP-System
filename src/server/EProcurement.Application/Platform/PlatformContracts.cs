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

public sealed record CreateCrossEntityGrantRequest(
    Guid SourceGovernmentEntityId,
    Guid TargetGovernmentEntityId,
    string Scope,
    DateTimeOffset? ExpiresAtUtc);

public sealed record CrossEntityGrantResponse(
    Guid Id,
    Guid SourceGovernmentEntityId,
    Guid TargetGovernmentEntityId,
    string Scope,
    DateTimeOffset? ExpiresAtUtc,
    Guid CreatedByUserId,
    DateTimeOffset CreatedAtUtc);

public interface IPlatformEntityService
{
    Task<GovernmentEntityPage> ListAsync(int page, int pageSize, string? search, CancellationToken cancellationToken = default);

    Task<GovernmentEntityResponse> CreateAsync(CreateGovernmentEntityRequest request, CancellationToken cancellationToken = default);

    Task<GovernmentEntityResponse> UpdateAsync(Guid id, UpdateGovernmentEntityRequest request, CancellationToken cancellationToken = default);
}

public interface ICrossEntityGrantService
{
    Task<IReadOnlyList<CrossEntityGrantResponse>> ListAsync(CancellationToken cancellationToken = default);

    Task<CrossEntityGrantResponse> CreateAsync(CreateCrossEntityGrantRequest request, CancellationToken cancellationToken = default);

    Task RevokeAsync(Guid id, CancellationToken cancellationToken = default);
}
