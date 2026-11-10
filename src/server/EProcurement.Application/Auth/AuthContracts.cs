namespace EProcurement.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record ContextTokenResult(string AccessToken, DateTimeOffset ExpiresAtUtc);

public sealed record AccessTokenResult(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    string RefreshToken,
    string CsrfToken,
    DateTimeOffset RefreshExpiresAtUtc);

public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    Guid? ActiveGovernmentEntityId,
    Guid? SupplierOrganizationId);

public sealed record EntityMembershipSummaryResponse(
    Guid MembershipId,
    Guid GovernmentEntityId,
    string EntityCode,
    string NameEn,
    string NameAr,
    string Status);

public sealed record SupplierMembershipSummaryResponse(
    Guid MembershipId,
    Guid SupplierId,
    string SupplierCode,
    string LegalName,
    string? LegalNameAr,
    string Status);

public sealed record SelectEntityContextRequest(Guid GovernmentEntityId);

public sealed record SelectSupplierContextRequest(Guid SupplierId);

public sealed record CapabilitiesResponse(
    IReadOnlyList<string> Permissions,
    Guid? ActiveGovernmentEntityId,
    Guid? SupplierOrganizationId);

public interface IAccessTokenFactory
{
    AccessTokenIssue Issue(
        Guid userId,
        string email,
        Guid? governmentEntityId,
        Guid? supplierOrganizationId,
        IReadOnlyCollection<string> permissions);
}

public sealed record AccessTokenIssue(string Token, DateTimeOffset ExpiresAtUtc);

public interface IAuthService
{
    Task<AccessTokenResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task<AccessTokenResult> RefreshAsync(string refreshToken, string csrfToken, CancellationToken cancellationToken = default);

    Task LogoutAsync(string? refreshToken, string csrfToken, CancellationToken cancellationToken = default);

    Task<CurrentUserResponse> GetMeAsync(CancellationToken cancellationToken = default);
}

public interface IDiscoveryService
{
    Task<IReadOnlyList<EntityMembershipSummaryResponse>> ListOwnEntityMembershipsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SupplierMembershipSummaryResponse>> ListOwnSupplierMembershipsAsync(CancellationToken cancellationToken = default);

    Task<ContextTokenResult> SwitchEntityAsync(
        SelectEntityContextRequest request,
        string? refreshToken,
        CancellationToken cancellationToken = default);

    Task<ContextTokenResult> SwitchSupplierAsync(
        SelectSupplierContextRequest request,
        string? refreshToken,
        CancellationToken cancellationToken = default);

    Task<CapabilitiesResponse> GetCapabilitiesAsync(CancellationToken cancellationToken = default);
}
